using System;

namespace ShutdownTimer.Services
{
    /// <summary>
    /// 自定时调度器：由程序自己的计时器周期调用 <see cref="Tick"/>，
    /// 到设定时间后直接执行关机 / 重启 / 休眠指令（无 Windows 倒计时提示）。
    /// </summary>
    public static class ShutdownScheduler
    {
        private static readonly object _lock = new();
        private static string? _lastFiredKey;

        /// <summary>
        /// 每 tick 检查一次当前时间，命中某个设定时间点就执行对应动作。
        /// 建议每 10~30 秒调用一次。
        /// </summary>
        public static void Tick()
        {
            try
            {
                var c = AppConfig.Load();
                var now = DateTime.Now;
                string hhmm = $"{now.Hour:D2}:{now.Minute:D2}";

                // 关机（支持多个时间段 + 按星期几）
                if (c.Enabled && c.ShutdownTimes != null)
                {
                    for (int i = 0; i < c.ShutdownTimes.Count; i++)
                    {
                        string entry = c.ShutdownTimes[i];
                        if (ShutdownTimeUtil.Matches(entry, now))
                        {
                            if (TryFire($"shutdown:{now:yyyyMMdd}:{now.DayOfWeek}:{hhmm}"))
                            {
                                // 单次（@ 前缀）条目：触发后自动停用，避免每天都执行
                                if (ShutdownTimeUtil.IsOnce(entry))
                                {
                                    try
                                    {
                                        c.ShutdownTimes[i] = ShutdownTimeUtil.SetEnabled(ShutdownTimeUtil.ClearOnce(entry), false);
                                        c.Save();
                                    }
                                    catch { }
                                }
                                ShutdownHelper.ShutdownNow();
                            }
                            return;
                        }
                    }
                }

                // 重启
                if (c.AutoRestartEnabled &&
                    DayMatches(c.AutoRestartDays, now) &&
                    now.Hour == c.AutoRestartHour && now.Minute == c.AutoRestartMinute)
                {
                    if (TryFire($"restart:{now:yyyyMMdd}:{hhmm}"))
                        ShutdownHelper.RestartNow();
                    return;
                }

                // 休眠
                if (c.AutoHibernateEnabled &&
                    DayMatches(c.AutoHibernateDays, now) &&
                    now.Hour == c.AutoHibernateHour && now.Minute == c.AutoHibernateMinute)
                {
                    if (TryFire($"hibernate:{now:yyyyMMdd}:{hhmm}"))
                        ShutdownHelper.Hibernate();
                    return;
                }

                // 关机前提醒：距离下一次关机 1 分钟内时发一条 Windows 通知（每次只提醒一次）
                if (c.Enabled && c.ShutdownTimes != null)
                {
                    foreach (string entry in c.ShutdownTimes)
                    {
                        if (!ShutdownTimeUtil.IsEnabled(entry)) continue;
                        DateTime? next = ShutdownTimeUtil.NextOccurrence(entry, now);
                        if (next == null) continue;
                        TimeSpan delta = next.Value - now;
                        if (delta > TimeSpan.Zero && delta <= TimeSpan.FromSeconds(70))
                        {
                            if (TryFire($"remind:{next.Value:yyyyMMddHHmm}"))
                                NotificationService.Show(Loc.T("关机提醒"), Loc.T("将在 1 分钟后自动关机。"));
                            break;
                        }
                    }
                }

                // 条件触发：空闲超过 N 分钟 → 自动关机（同一分钟内只触发一次）
                if (c.IdleShutdownMinutes > 0)
                {
                    TimeSpan idle = IdleTime.GetIdleTime();
                    if (idle.TotalMinutes >= c.IdleShutdownMinutes)
                    {
                        if (TryFire($"idle:{now:yyyyMMddHHmm}"))
                        {
                            NotificationService.Show(Loc.T("空闲自动关机"),
                                string.Format(Loc.T("已空闲 {0} 分钟，即将自动关机。"), c.IdleShutdownMinutes));
                            ShutdownHelper.ShutdownNow();
                        }
                        return;
                    }
                }

                // 清理计划：每天在设定时间清理一次临时文件
                if (c.CleanupScheduleEnabled &&
                    now.Hour == c.CleanupHour && now.Minute == c.CleanupMinute &&
                    c.CleanupLastRun != now.ToString("yyyy-MM-dd"))
                {
                    c.CleanupLastRun = now.ToString("yyyy-MM-dd");
                    try { c.Save(); } catch { }
                    _ = System.Threading.Tasks.Task.Run(() =>
                    {
                        try
                        {
                            var (count, freed) = CleanupService.CleanTempFolders();
                            NotificationService.Show(Loc.T("定时清理完成"),
                                string.Format(Loc.T("已清理 {0} 个临时文件，释放 {1}。"), count, SystemInfoService.FormatBytes(freed)));
                        }
                        catch { }
                    });
                }
            }
            catch { }
        }

        /// <summary>星期条件：null / 空 / 7 天都算每天。</summary>
        private static bool DayMatches(System.Collections.Generic.List<int>? days, DateTime now)
        {
            if (days == null || days.Count == 0 || days.Count >= 7) return true;
            return days.Contains((int)now.DayOfWeek);
        }

        /// <summary>同一分钟内只触发一次，避免重复执行。</summary>
        private static bool TryFire(string key)
        {
            lock (_lock)
            {
                if (_lastFiredKey == key) return false;
                _lastFiredKey = key;
                return true;
            }
        }
    }
}
