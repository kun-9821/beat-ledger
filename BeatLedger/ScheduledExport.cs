using System.Diagnostics;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;

namespace BeatLedger
{
    /// <summary>
    /// The daily HTML export as a task of the Windows Task Scheduler (from the export window): registered, replaced and deleted with
    /// schtasks.exe under one name. The task runs the export window's command line (every option written out) every day at a time,
    /// as the signed-in user while signed in (no password kept), and runs late when the PC was off at that time (StartWhenAvailable)
    /// </summary>
    static class ScheduledExport
    {
        public const string TaskName = "Beat Ledger HTMLエクスポート";

        /// <summary>The time of day of the registered task, null when there is none (or it can't be read)</summary>
        public static TimeSpan? RegisteredTime()
        {
            var (code, output) = Run("/Query", "/TN", TaskName, "/XML");
            if (code != 0) { return null; }
            var m = Regex.Match(output, @"<StartBoundary>\d{4}-\d{2}-\d{2}T(\d{2}):(\d{2})");
            return m.Success ? new TimeSpan(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), 0) : TimeSpan.Zero;
        }

        /// <summary>Registers (or replaces) the task. Returns null when done, else schtasks' message</summary>
        public static string Register(string exe, string arguments, TimeSpan time, bool runLate)
        {
            var start = DateTime.Today.Add(time);
            string E(string s) => SecurityElement.Escape(s);
            var xml = $@"<?xml version=""1.0"" encoding=""UTF-16""?>
<Task version=""1.2"" xmlns=""http://schemas.microsoft.com/windows/2004/02/mit/task"">
  <RegistrationInfo>
    <Description>{E("Beat Ledger の HTML エクスポート（Beat Ledger の「HTMLエクスポート...」から登録）")}</Description>
  </RegistrationInfo>
  <Triggers>
    <CalendarTrigger>
      <StartBoundary>{start:yyyy-MM-ddTHH:mm:ss}</StartBoundary>
      <Enabled>true</Enabled>
      <ScheduleByDay><DaysInterval>1</DaysInterval></ScheduleByDay>
    </CalendarTrigger>
  </Triggers>
  <Principals>
    <Principal id=""Author"">
      <LogonType>InteractiveToken</LogonType>
      <RunLevel>LeastPrivilege</RunLevel>
    </Principal>
  </Principals>
  <Settings>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <StartWhenAvailable>{(runLate ? "true" : "false")}</StartWhenAvailable>
    <ExecutionTimeLimit>PT2H</ExecutionTimeLimit>
    <Enabled>true</Enabled>
  </Settings>
  <Actions Context=""Author"">
    <Exec>
      <Command>{E(exe)}</Command>
      <Arguments>{E(arguments)}</Arguments>
      <WorkingDirectory>{E(Path.GetDirectoryName(exe))}</WorkingDirectory>
    </Exec>
  </Actions>
</Task>
";
            var file = Path.Combine(Path.GetTempPath(), $"beatledger-task-{Guid.NewGuid():N}.xml");
            try
            {
                File.WriteAllText(file, xml, Encoding.Unicode); /* schtasks /XML reads UTF-16 */
                var (code, output) = Run("/Create", "/TN", TaskName, "/XML", file, "/F");
                return code == 0 ? null : output.Trim();
            }
            finally { try { File.Delete(file); } catch (IOException) { } }
        }

        /// <summary>Deletes the task. Returns null when done, else schtasks' message</summary>
        public static string Delete()
        {
            var (code, output) = Run("/Delete", "/TN", TaskName, "/F");
            return code == 0 ? null : output.Trim();
        }

        static (int code, string output) Run(params string[] args)
        {
            /* schtasks writes its messages in the console's code page (CP932 on Japanese Windows) */
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            var oem = Encoding.GetEncoding(System.Globalization.CultureInfo.CurrentCulture.TextInfo.OEMCodePage);
            var psi = new ProcessStartInfo("schtasks.exe")
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = oem, StandardErrorEncoding = oem,
            };
            foreach (var a in args) { psi.ArgumentList.Add(a); }
            using var p = Process.Start(psi);
            var output = p.StandardOutput.ReadToEndAsync();
            var error = p.StandardError.ReadToEndAsync();
            p.WaitForExit(30000);
            return (p.HasExited ? p.ExitCode : -1, output.Result + error.Result);
        }
    }

    /// <summary>Registering the export window's command as a daily task (ScheduledExport)</summary>
    sealed class ScheduledExportDialog : Form
    {
        readonly DateTimePicker time = new() { Format = DateTimePickerFormat.Custom, CustomFormat = "HH:mm", ShowUpDown = true, Width = 90 };
        readonly CheckBox runLate = new() { Text = "その時刻に PC が止まっていたら、次に起動したときに実行", AutoSize = true, Checked = true };
        readonly Label state = new() { AutoSize = true };
        readonly Button delete = new() { Text = "登録を削除", AutoSize = true };

        public ScheduledExportDialog(string exe, string arguments)
        {
            Text = "タスク スケジューラーに登録";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(10);
            var registered = ScheduledExport.RegisteredTime();
            time.Value = DateTime.Today.Add(registered ?? new TimeSpan(2, 0, 0));

            var register = new Button { Text = registered != null ? "登録し直す" : "登録する", AutoSize = true };
            var close = new Button { Text = "閉じる", DialogResult = DialogResult.Cancel, AutoSize = true };
            CancelButton = close;
            register.Click += (_, _) =>
            {
                var error = ScheduledExport.Register(exe, arguments, time.Value.TimeOfDay, runLate.Checked);
                if (error != null)
                {
                    MessageBox.Show(this, $"登録できませんでした。\n{error}", Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                MessageBox.Show(this, $"毎日 {time.Value:HH:mm} に書き出すタスクを登録しました。", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                Close();
            };
            delete.Click += (_, _) =>
            {
                if (MessageBox.Show(this, $"タスク「{ScheduledExport.TaskName}」を削除しますか？", Text, MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) { return; }
                var error = ScheduledExport.Delete();
                if (error != null) { MessageBox.Show(this, $"削除できませんでした。\n{error}", Text, MessageBoxButtons.OK, MessageBoxIcon.Error); return; }
                Close();
            };
            delete.Enabled = registered != null;
            state.Text = registered != null ? $"登録済み（毎日 {registered:hh\\:mm}）" : "未登録";

            var layout = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Dock = DockStyle.Fill };
            var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
            row.Controls.AddRange(new Control[]
            {
                new Label { Text = "毎日", AutoSize = true, Margin = new Padding(3, 6, 3, 0) }, time,
                new Label { Text = "に書き出す", AutoSize = true, Margin = new Padding(3, 6, 3, 0) },
                new HelpMark($"タスク スケジューラーに「{ScheduledExport.TaskName}」の名前で登録します（同じ名前があれば置き換え）。\n" +
                             "実行するのは「HTMLエクスポート」の画面に出ているコマンド（フォルダ・プレー履歴・画像の選択もその内容）です。\n" +
                             "選択を変えたときは、登録し直してください。\n" +
                             "Windows にサインインしている間だけ動きます（パスワードは預かりません）。画面は出ず、結果はデータフォルダの export-pb.log に残ります。")
                { Margin = new Padding(2, 6, 3, 0) },
            });
            layout.Controls.Add(row);
            layout.Controls.Add(runLate);
            layout.Controls.Add(new FlowLayoutPanel
            {
                AutoSize = true, WrapContents = false, Margin = new Padding(0, 6, 0, 0),
                Controls = { new Label { Text = "状態:", AutoSize = true, Margin = new Padding(3, 3, 3, 0) }, state },
            });
            var buttons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, Margin = new Padding(0, 10, 0, 0) };
            buttons.Controls.AddRange(new Control[] { close, register, delete });
            layout.Controls.Add(buttons);
            Controls.Add(layout);
        }
    }
}
