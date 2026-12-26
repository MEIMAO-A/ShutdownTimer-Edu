using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using FolderGuard.Core;
using ShutdownTimer.Services;

// 无依赖的轻量逻辑测试：dotnet run --project Tests/LogicTests/LogicTests.csproj -c Release
int passed = 0, failed = 0;

void Check(bool cond, string name)
{
    if (cond) { passed++; Console.WriteLine("  ok   " + name); }
    else { failed++; Console.WriteLine("  FAIL " + name); }
}

Console.WriteLine("== ShutdownTimeUtil ==");

Check(ShutdownTimeUtil.TryParse("22:30", out bool e1, out bool once1, out HashSet<int> d1, out int h1, out int m1)
      && e1 && !once1 && d1.Count == 7 && h1 == 22 && m1 == 30, "parse daily 22:30");

Check(ShutdownTimeUtil.TryParse("!1,3,5:07:15", out bool e2, out bool once2, out HashSet<int> d2, out int h2, out int m2)
      && !e2 && !once2 && d2.Count == 3 && d2.Contains(1) && d2.Contains(3) && d2.Contains(5) && h2 == 7 && m2 == 15,
      "parse disabled 1,3,5:07:15");

Check(ShutdownTimeUtil.TryParse("@23:00", out bool e3, out bool once3, out _, out int h3, out int m3)
      && e3 && once3 && h3 == 23 && m3 == 0, "parse once @23:00");

Check(ShutdownTimeUtil.TryParse("!@1:06:05", out bool e4, out bool once4, out HashSet<int> d4, out int h4, out int m4)
      && !e4 && once4 && d4.Count == 1 && d4.Contains(1) && h4 == 6 && m4 == 5, "parse disabled once !@1:06:05");

Check(!ShutdownTimeUtil.TryParse("25:00", out _, out _, out _, out _, out _), "reject hour 25");
Check(!ShutdownTimeUtil.TryParse("12:60", out _, out _, out _, out _, out _), "reject minute 60");
Check(!ShutdownTimeUtil.TryParse("abc", out _, out _, out _, out _, out _), "reject garbage");

Check(ShutdownTimeUtil.Format(true, new[] { 1, 2, 3, 4, 5 }, 22, 0) == "1,2,3,4,5:22:00", "format weekdays");
Check(ShutdownTimeUtil.Format(true, new[] { 0, 1, 2, 3, 4, 5, 6 }, 23, 0) == "23:00", "format all days -> daily");
Check(ShutdownTimeUtil.Format(true, new[] { 0, 6 }, 23, 0, once: true) == "@6,0:23:00" || ShutdownTimeUtil.Format(true, new[] { 0, 6 }, 23, 0, once: true).StartsWith("@"), "format once has @ prefix");
Check(ShutdownTimeUtil.Format(false, new[] { 1 }, 7, 5) == "!1:07:05", "format disabled");

Check(ShutdownTimeUtil.IsOnce("@23:00") && !ShutdownTimeUtil.IsOnce("23:00") && ShutdownTimeUtil.IsOnce("!@23:00"), "IsOnce");
Check(ShutdownTimeUtil.ClearOnce("!@1:06:05") == "!1:06:05", "ClearOnce keeps disabled flag");
Check(ShutdownTimeUtil.IsEnabled("22:30") && !ShutdownTimeUtil.IsEnabled("!22:30") && ShutdownTimeUtil.IsEnabled("@22:30"), "IsEnabled handles ! and @");
Check(ShutdownTimeUtil.SetEnabled("@22:30", false) == "!@22:30" && ShutdownTimeUtil.SetEnabled("!@22:30", true) == "@22:30", "SetEnabled roundtrip with once");

var monday = new DateTime(2026, 12, 28, 22, 30, 0); // Monday
Check(ShutdownTimeUtil.Matches("1,2,3,4,5:22:30", monday), "Matches weekday at time");
Check(!ShutdownTimeUtil.Matches("6,0:22:30", monday), "Matches rejects other weekday");
Check(!ShutdownTimeUtil.Matches("!1,2,3,4,5:22:30", monday), "disabled entry never matches");
Check(ShutdownTimeUtil.Matches("@1:22:30", monday), "once entry matches");

var next = ShutdownTimeUtil.NextOccurrence("1,2,3,4,5:22:30", new DateTime(2026, 12, 28, 21, 0, 0));
Check(next == monday, "NextOccurrence same day");
var next2 = ShutdownTimeUtil.NextOccurrence("1,2,3,4,5:22:30", new DateTime(2026, 12, 28, 22, 31, 0));
Check(next2 == monday.AddDays(1), "NextOccurrence skips to next weekday");
Check(ShutdownTimeUtil.NextOccurrence("!1:22:30", monday) == null, "NextOccurrence null when disabled");

Console.WriteLine("== VaultCrypto ==");

string tmp = Path.Combine(AppContext.BaseDirectory, "st-logictests-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(tmp);
try
{
    byte[] salt = VaultCrypto.NewSalt();
    byte[] key = VaultCrypto.DeriveKey("correct horse battery staple", salt, 1000);
    byte[] key2 = VaultCrypto.DeriveKey("correct horse battery staple", salt, 1000);
    Check(key.Length == 32 && key.SequenceEqual(key2), "DeriveKey deterministic + 32 bytes");
    Check(!VaultCrypto.DeriveKey("wrong password", salt, 1000).SequenceEqual(key), "DeriveKey differs for wrong password");

    string a = Path.Combine(tmp, "a.txt");
    string b = Path.Combine(tmp, "b.bin");
    File.WriteAllText(a, "hello vault 你好", Encoding.UTF8);
    var rnd = new byte[300000];
    new Random(42).NextBytes(rnd);
    File.WriteAllBytes(b, rnd);

    int lastDone = 0, lastTotal = 0;
    var enc = VaultCrypto.EncryptFolder(tmp, key, (done, total) => { lastDone = done; lastTotal = total; });
    Check(enc.Failed == 0 && enc.Processed == 2, $"EncryptFolder processed 2 files (processed={enc.Processed}, failed={enc.Failed})");
    Check(lastDone == lastTotal && lastTotal == 2, "EncryptFolder reports progress up to total");
    Check(VaultCrypto.IsVaultFile(a) && VaultCrypto.IsVaultFile(b), "files are vault format after encrypt");
    Check(!File.ReadAllText(a).Contains("hello vault"), "plaintext not visible after encrypt");

    var dec = VaultCrypto.DecryptFolder(tmp, key);
    Check(dec.Failed == 0 && dec.Processed == 2, $"DecryptFolder processed 2 files (processed={dec.Processed}, failed={dec.Failed})");
    Check(!VaultCrypto.IsVaultFile(a) && File.ReadAllText(a, Encoding.UTF8) == "hello vault 你好", "text roundtrip");
    Check(File.ReadAllBytes(b).SequenceEqual(rnd), "binary roundtrip");

    VaultCrypto.EncryptFolder(tmp, key);
    var bad = VaultCrypto.DecryptFolder(tmp, VaultCrypto.DeriveKey("wrong", salt, 1000));
    Check(bad.Failed > 0, "wrong key cannot decrypt");
    VaultCrypto.DecryptFolder(tmp, key);

    byte[] vaultKey = VaultCrypto.NewSalt();
    string wrapped = VaultCrypto.WrapKey(key, vaultKey);
    Check(VaultCrypto.TryUnwrapKey(key, wrapped)?.SequenceEqual(vaultKey) == true, "WrapKey/TryUnwrapKey roundtrip");
    Check(VaultCrypto.TryUnwrapKey(key2, wrapped)?.SequenceEqual(vaultKey) == true, "TryUnwrapKey with same derived key");
    Check(VaultCrypto.TryUnwrapKey(VaultCrypto.DeriveKey("wrong", salt, 1000), wrapped) == null, "TryUnwrapKey rejects wrong key");
    Check(VaultCrypto.TryUnwrapKey(key, "not-base64!!") == null, "TryUnwrapKey handles bad input");
}
finally
{
    try { Directory.Delete(tmp, true); } catch { }
}

Console.WriteLine();
Console.WriteLine($"passed={passed} failed={failed}");
return failed == 0 ? 0 : 1;
