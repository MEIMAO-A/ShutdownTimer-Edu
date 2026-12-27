using System;
using System.Collections.Generic;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using ShutdownTimer.Services;

namespace ShutdownTimer.Pages
{
    public sealed partial class SystemStatusPage : Page
    {
        private readonly List<DiskInfo> _disks = new();
        private readonly List<double> _memHistory = new();
        private readonly List<double> _cpuHistory = new();
        private Microsoft.UI.Dispatching.DispatcherQueueTimer? _historyTimer;
        private const int HistoryMaxPoints = 60;

        public SystemStatusPage()
        {
            this.InitializeComponent();
            ShutdownTimer.Services.Localizer.ApplyOnLoaded(Content as Microsoft.UI.Xaml.FrameworkElement);
            DiskHost.ItemsSource = _disks;
            Refresh();
            Loaded += SystemStatusPage_Loaded;
            Unloaded += SystemStatusPage_Unloaded;
        }

        // ==================== 状态历史曲线（每 2 秒采样，保留最近 2 分钟） ====================

        private void SystemStatusPage_Loaded(object sender, RoutedEventArgs e) => StartHistory();

        private void SystemStatusPage_Unloaded(object sender, RoutedEventArgs e) => StopHistory();

        private void StartHistory()
        {
            try
            {
                SampleHistory();
                _historyTimer = DispatcherQueue.CreateTimer();
                _historyTimer.Interval = TimeSpan.FromSeconds(2);
                _historyTimer.IsRepeating = true;
                _historyTimer.Tick += (_, _) => SampleHistory();
                _historyTimer.Start();
            }
            catch { }
        }

        private void StopHistory()
        {
            try { _historyTimer?.Stop(); } catch { }
            _historyTimer = null;
        }

        private void SampleHistory()
        {
            try
            {
                var mem = SystemInfoService.GetMemory();
                double cpu = SystemInfoService.GetCpuUsagePercent();
                _memHistory.Add(Math.Max(0, Math.Min(100, mem.usedPercent)));
                _cpuHistory.Add(cpu);
                if (_memHistory.Count > HistoryMaxPoints) _memHistory.RemoveAt(0);
                if (_cpuHistory.Count > HistoryMaxPoints) _cpuHistory.RemoveAt(0);
                DrawHistory();
                HistorySummaryText.Text = string.Format(Loc.T("内存 {0:0}% · CPU {1:0}% · 采样 {2} 次"),
                    _memHistory[_memHistory.Count - 1], _cpuHistory[_cpuHistory.Count - 1], _memHistory.Count);
            }
            catch { }
        }

        private void HistoryHost_SizeChanged(object sender, SizeChangedEventArgs e) => DrawHistory();

        private void DrawHistory()
        {
            try
            {
                double w = HistoryHost.ActualWidth;
                double h = HistoryHost.ActualHeight;
                if (w < 10 || h < 10) return;
                HistoryCanvas.Children.Clear();

                for (int i = 1; i <= 3; i++)
                {
                    HistoryCanvas.Children.Add(new Microsoft.UI.Xaml.Shapes.Line
                    {
                        X1 = 0, X2 = w, Y1 = h * i / 4.0, Y2 = h * i / 4.0,
                        Stroke = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(40, 128, 128, 128)),
                        StrokeThickness = 1
                    });
                }

                AddHistoryPolyline(_memHistory, w, h, Windows.UI.Color.FromArgb(255, 76, 141, 255));
                AddHistoryPolyline(_cpuHistory, w, h, Windows.UI.Color.FromArgb(255, 255, 152, 0));
            }
            catch { }
        }

        private void AddHistoryPolyline(List<double> values, double w, double h, Windows.UI.Color color)
        {
            if (values.Count < 2) return;
            var poly = new Microsoft.UI.Xaml.Shapes.Polyline
            {
                Stroke = new Microsoft.UI.Xaml.Media.SolidColorBrush(color),
                StrokeThickness = 2,
                StrokeLineJoin = Microsoft.UI.Xaml.Media.PenLineJoin.Round
            };
            double step = w / (HistoryMaxPoints - 1);
            int offset = HistoryMaxPoints - values.Count;
            for (int i = 0; i < values.Count; i++)
            {
                double x = (offset + i) * step;
                double y = h - (Math.Max(0, Math.Min(100, values[i])) / 100.0) * h;
                poly.Points.Add(new Windows.Foundation.Point(x, y));
            }
            HistoryCanvas.Children.Add(poly);
        }

        private void Refresh_Click(object sender, RoutedEventArgs e) => Refresh();

        private void Refresh()
        {
            try
            {
                OsText.Text = SystemInfoService.GetOsName();
                UptimeText.Text = SystemInfoService.FormatUptime(SystemInfoService.GetUptime());
                CpuText.Text = SystemInfoService.GetCpuName();
                CoresText.Text = SystemInfoService.GetCpuCores() + " " + Loc.T("线程");

                var mem = SystemInfoService.GetMemory();
                MemoryText.Text = $"{SystemInfoService.FormatBytes(mem.totalBytes - mem.availBytes)} / " +
                                  $"{SystemInfoService.FormatBytes(mem.totalBytes)}  ({mem.usedPercent:0}%)";

                _disks.Clear();
                foreach (var d in SystemInfoService.GetDisks())
                    _disks.Add(d);

                UpdatedText.Text = Loc.T("更新于") + " " + DateTime.Now.ToString("HH:mm:ss");
            }
            catch { }
        }
    }
}
