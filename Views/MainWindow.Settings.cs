using System.IO;
using System.Text.Json;
using System.Windows;

namespace TwinCord;

public partial class MainWindow : Window
{
    private void SettingsButton_Click(object sender, RoutedEventArgs e) => OpenSettings();

    private void OpenSettings()
    {
        // 二重に開いて後から保存した方だけが反映されるのを防ぐ
        if (_settingsWindow?.IsLoaded == true)
        {
            _settingsWindow.Activate();
            return;
        }
        // 編集開始時点の値を残し、保存時は変わった項目だけ反映する
        // (画面表示中にホットキーや配置保存で変わった値を上書きしないため)
        var baseline = _settings.Clone();
        var draft = _settings.Clone();
        var w = new SettingsWindow(draft) { Owner = IsVisible ? this : null };
        w.Diagnose = RunDiagnosticsAsync;
        w.CheckUpdate = CheckForUpdateAsync;
        w.ExportRequested = ExportBundle;
        w.ImportRequested = ImportBundle;
        w.TestNotifyRequested = SendTestNotification;
        _settingsWindow = w;
        try
        {
            if (w.ShowDialog() == true)
            {
                _settings.ApplyChangedFrom(baseline, draft);
                _settings.Save();
                // 名前はインポートでも変わるため、旧names.txtとレール表示も合わせる
                SaveNames();
                RefreshRail();
                ApplySettings();
            }
        }
        finally
        {
            _settingsWindow = null;
        }
        UpdateGearAlert();
    }

    private string ExportBundle(AppSettings settings)
    {
        try
        {
            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Filter = "TwinCord設定(*.twincord.json)|*.twincord.json",
                FileName = "twincord-backup.twincord.json",
            };
            if (dlg.ShowDialog() != true) return "キャンセルしました。";
            var bundle = new
            {
                app = "TwinCord",
                version = 1,
                settings,
                names = new[] { settings.Acc1Name, settings.Acc2Name },
            };
            File.WriteAllText(dlg.FileName,
                JsonSerializer.Serialize(bundle, new JsonSerializerOptions { WriteIndented = true }));
            return "エクスポートしました: " + dlg.FileName;
        }
        catch (Exception ex)
        {
            return "失敗: " + ex.Message;
        }
    }

    private string ImportBundle()
    {
        try
        {
            // インポート先は設定画面の編集中コピー。「保存」を押すまで確定しない
            // (誤ったファイルを選んでもキャンセルで元に戻せるようにするため)
            var target = _settingsWindow?.Draft;
            if (target is null) return "設定画面が開かれていません。";

            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "TwinCord設定(*.twincord.json)|*.twincord.json",
            };
            if (dlg.ShowDialog() != true) return "キャンセルしました。";
            using var doc = JsonDocument.Parse(File.ReadAllText(dlg.FileName));
            var r = doc.RootElement;
            if (!r.TryGetProperty("app", out var a) || a.GetString() != "TwinCord")
                return "TwinCordの設定ファイルではありません。";
            bool changed = false;
            if (r.TryGetProperty("settings", out var s))
            {
                var ns = JsonSerializer.Deserialize<AppSettings>(s.GetRawText());
                if (ns is not null)
                {
                    ns.NormalizeValues();
                    ns.NamesMigrated = true; // 旧names.txtを後から読み直さない
                    target.CopyFrom(ns);
                    changed = true;
                }
            }
            // 旧形式のバンドルに含まれる名前も受け付ける
            if (r.TryGetProperty("names", out var nm) && nm.ValueKind == JsonValueKind.Array)
            {
                var arr = nm.EnumerateArray().Select(e => AppSettings.CleanName(e.GetString())).ToArray();
                if (arr.Length > 0 && arr[0].Length > 0) target.Acc1Name = arr[0];
                if (arr.Length > 1 && arr[1].Length > 0) target.Acc2Name = arr[1];
                target.NamesMigrated = true;
                changed = true;
            }
            if (!changed) return "インポートできる設定がありませんでした。";
            // 開いている設定画面の表示も更新する
            _settingsWindow?.RefreshUi();
            return "インポートしました。「保存」を押すと反映されます。";
        }
        catch (Exception ex)
        {
            return "失敗: " + ex.Message;
        }
    }

    private void ApplySettings()
    {
        ApplyRunKey(_settings.StartWithWindows);
        _tray.Ensure();
        SetZoom(View1, _settings.Zoom1);
        SetZoom(View2, _settings.Zoom2);
        if (!_settings.UnreadBadge)
        {
            Badge1.Visibility = Visibility.Collapsed;
            Badge2.Visibility = Visibility.Collapsed;
        }
        // 「アプリをダウンロード」を隠す設定は、再読み込みを待たず今のページへ反映する(解除も同じ)
        _ = ApplyHideDownloadAsync(1, View1, _settings.HideDownloadButton);
        _ = ApplyHideDownloadAsync(2, View2, _settings.HideDownloadButton);
    }

    private static void ApplyRunKey(bool enable)
    {
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                AppConstants.RunKeyPath, true);
            if (key is null) return;
            if (!enable)
            {
                key.DeleteValue(AppConstants.RunKeyName, false);
                return;
            }

            // 開発時の `dotnet TwinCord.dll` を登録すると、引数なしのdotnet.exeが
            // 起動して何も表示されない。配布用のTwinCord.exeのときだけ登録する。
            var exe = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exe)
                || !string.Equals(Path.GetFileName(exe), AppConstants.AppName + ".exe",
                    StringComparison.OrdinalIgnoreCase))
                return;
            key.SetValue(AppConstants.RunKeyName, "\"" + exe + "\"");
        }
        catch { }
    }

}
