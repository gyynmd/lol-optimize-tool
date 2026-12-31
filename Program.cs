using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Security.Principal;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("英雄联盟清理工具")]
[assembly: AssemblyDescription("自动检测/手动选择英雄联盟安装目录，需要管理员权限")]
[assembly: AssemblyProduct("LOL_Optimize")]
[assembly: AssemblyVersion("1.0.1.0")]
[assembly: AssemblyFileVersion("1.0.1.0")]

namespace LolOptimize
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
#if TEST
            if (args.Length >= 2 && args[0].Equals("/testdetect", StringComparison.OrdinalIgnoreCase))
            {
                string p = LolPaths.Detect();
                File.WriteAllText(args[1], p == null ? "" : p, new UTF8Encoding(false));
                return;
            }
            if (args.Length >= 3 && args[0].Equals("/testclean", StringComparison.OrdinalIgnoreCase))
            {
                string report = Cleaner.Run(args[1]);
                File.WriteAllText(args[2], report, new UTF8Encoding(false));
                return;
            }
            if (args.Length >= 3 && args[0].Equals("/testrunning", StringComparison.OrdinalIgnoreCase))
            {
                string running = LolPaths.FindRunningProcesses(args[1]);
                File.WriteAllText(args[2], running == null ? "" : running, new UTF8Encoding(false));
                return;
            }
#endif
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    internal static class LolPaths
    {
        public static string Detect()
        {
            List<string> candidates = new List<string>();

            string fromProcess = DetectFromRunningProcess();
            if (!string.IsNullOrEmpty(fromProcess))
            {
                candidates.Add(fromProcess);
            }

            AddStringValue(candidates, Registry.CurrentUser, @"Software\Tencent\LOL", "InstallPath");
            AddSetupValue(candidates, Registry.CurrentUser, @"Software\Tencent\LOL");
            AddStringValue(candidates, Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Tencent\LOL", "InstallPath");
            AddSetupValue(candidates, Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Tencent\LOL");
            AddStringValue(candidates, Registry.LocalMachine, @"SOFTWARE\Tencent\LOL", "InstallPath");
            AddSetupValue(candidates, Registry.LocalMachine, @"SOFTWARE\Tencent\LOL");

            AddUninstallEntries(candidates, Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall");
            AddUninstallEntries(candidates, Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall");
            AddUninstallEntries(candidates, Registry.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall");

            AddCommonPaths(candidates);

            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string raw in candidates)
            {
                string dir = Normalize(raw);
                if (dir == null || !seen.Add(dir))
                {
                    continue;
                }
                if (IsValid(dir))
                {
                    return dir;
                }
            }
            return null;
        }

        public static bool IsValid(string dir)
        {
            if (string.IsNullOrEmpty(dir))
            {
                return false;
            }
            try
            {
                if (!Directory.Exists(dir))
                {
                    return false;
                }
                if (File.Exists(Path.Combine(dir, "LeagueClient", "LeagueClient.exe")))
                {
                    return true;
                }
                if (File.Exists(Path.Combine(dir, "LeagueClient", "LeagueClientUx.exe")))
                {
                    return true;
                }
                bool tcls = File.Exists(Path.Combine(dir, "TCLS", "Client.exe"));
                bool launcher = File.Exists(Path.Combine(dir, "Launcher", "Client.exe"));
                return tcls && launcher;
            }
            catch
            {
                return false;
            }
        }

        public static string FindRunningProcesses(string lolDir)
        {
            string root;
            try
            {
                root = Path.GetFullPath(lolDir).TrimEnd('\\') + "\\";
            }
            catch
            {
                root = lolDir.TrimEnd('\\') + "\\";
            }

            List<string> found = new List<string>();
            Process[] processes = Process.GetProcesses();
            Process current = Process.GetCurrentProcess();
            int currentPid = current.Id;
            string currentExe = null;
            try
            {
                currentExe = current.MainModule.FileName;
            }
            catch
            {
            }
            try
            {
                foreach (Process p in processes)
                {
                    if (p.Id == currentPid)
                    {
                        continue;
                    }

                    bool hit = false;
                    try
                    {
                        string path = p.MainModule.FileName;
                        if (!string.IsNullOrEmpty(path) &&
                            path.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                        {
                            hit = true;
                        }
                        if (!string.IsNullOrEmpty(currentExe) &&
                            !string.IsNullOrEmpty(path) &&
                            string.Equals(path, currentExe, StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }
                    }
                    catch
                    {
                    }

                    if (!hit)
                    {
                        string n = p.ProcessName;
                        if (n.Equals("LeagueClient", StringComparison.OrdinalIgnoreCase) ||
                            n.Equals("LeagueClientUx", StringComparison.OrdinalIgnoreCase) ||
                            n.Equals("LeagueClientUxRender", StringComparison.OrdinalIgnoreCase) ||
                            n.Equals("RiotClientServices", StringComparison.OrdinalIgnoreCase))
                        {
                            hit = true;
                        }
                    }

                    if (hit)
                    {
                        found.Add(p.ProcessName + " (PID " + p.Id.ToString() + ")");
                    }
                }
            }
            finally
            {
                foreach (Process p in processes)
                {
                    p.Dispose();
                }
                current.Dispose();
            }

            if (found.Count == 0)
            {
                return null;
            }
            return string.Join("\r\n", found.ToArray());
        }

        private static string Normalize(string raw)
        {
            if (string.IsNullOrEmpty(raw))
            {
                return null;
            }
            try
            {
                string s = raw.Trim().Trim('"');
                if (s.Length == 0)
                {
                    return null;
                }
                s = Environment.ExpandEnvironmentVariables(s);
                if (File.Exists(s))
                {
                    s = Path.GetDirectoryName(s);
                }
                if (string.IsNullOrEmpty(s) || !Directory.Exists(s))
                {
                    return null;
                }
                s = Path.GetFullPath(s);
                if (s.Length > 3)
                {
                    s = s.TrimEnd('\\');
                }
                return s;
            }
            catch
            {
                return null;
            }
        }

        private static string DetectFromRunningProcess()
        {
            string[] names = new string[] { "LeagueClient", "LeagueClientUx", "LeagueClientUxRender" };
            Process[] processes = Process.GetProcesses();
            try
            {
                foreach (Process p in processes)
                {
                    bool match = false;
                    foreach (string name in names)
                    {
                        if (p.ProcessName.Equals(name, StringComparison.OrdinalIgnoreCase))
                        {
                            match = true;
                            break;
                        }
                    }
                    if (!match)
                    {
                        continue;
                    }
                    try
                    {
                        string exe = p.MainModule.FileName;
                        string dir = Path.GetDirectoryName(exe);
                        if (!string.IsNullOrEmpty(dir) &&
                            Path.GetFileName(dir).Equals("LeagueClient", StringComparison.OrdinalIgnoreCase))
                        {
                            string parent = Path.GetDirectoryName(dir);
                            if (!string.IsNullOrEmpty(parent))
                            {
                                return parent;
                            }
                        }
                    }
                    catch
                    {
                    }
                }
            }
            finally
            {
                foreach (Process p in processes)
                {
                    p.Dispose();
                }
            }
            return null;
        }

        private static void AddStringValue(List<string> list, RegistryKey root, string keyPath, string valueName)
        {
            try
            {
                using (RegistryKey key = root.OpenSubKey(keyPath))
                {
                    if (key == null)
                    {
                        return;
                    }
                    string value = key.GetValue(valueName) as string;
                    if (!string.IsNullOrEmpty(value))
                    {
                        list.Add(value);
                    }
                }
            }
            catch
            {
            }
        }

        private static void AddSetupValue(List<string> list, RegistryKey root, string keyPath)
        {
            try
            {
                using (RegistryKey key = root.OpenSubKey(keyPath))
                {
                    if (key == null)
                    {
                        return;
                    }
                    string value = key.GetValue("setup") as string;
                    if (string.IsNullOrEmpty(value))
                    {
                        return;
                    }
                    string exe = value.Trim().Trim('"');
                    string dir = Path.GetDirectoryName(exe);
                    if (string.IsNullOrEmpty(dir))
                    {
                        return;
                    }
                    string leaf = Path.GetFileName(dir);
                    if (leaf.Equals("TCLS", StringComparison.OrdinalIgnoreCase) ||
                        leaf.Equals("LeagueClient", StringComparison.OrdinalIgnoreCase) ||
                        leaf.Equals("Launcher", StringComparison.OrdinalIgnoreCase))
                    {
                        dir = Path.GetDirectoryName(dir);
                    }
                    if (!string.IsNullOrEmpty(dir))
                    {
                        list.Add(dir);
                    }
                }
            }
            catch
            {
            }
        }

        private static void AddUninstallEntries(List<string> list, RegistryKey root, string subKeyPath)
        {
            try
            {
                using (RegistryKey key = root.OpenSubKey(subKeyPath))
                {
                    if (key == null)
                    {
                        return;
                    }
                    foreach (string name in key.GetSubKeyNames())
                    {
                        try
                        {
                            using (RegistryKey sk = key.OpenSubKey(name))
                            {
                                if (sk == null)
                                {
                                    continue;
                                }
                                string displayName = sk.GetValue("DisplayName") as string;
                                if (string.IsNullOrEmpty(displayName))
                                {
                                    continue;
                                }
                                bool match = displayName.IndexOf("英雄联盟", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                             displayName.IndexOf("League of Legends", StringComparison.OrdinalIgnoreCase) >= 0;
                                if (!match)
                                {
                                    continue;
                                }
                                string location = sk.GetValue("InstallLocation") as string;
                                if (!string.IsNullOrEmpty(location))
                                {
                                    list.Add(location);
                                }
                                string uninstall = sk.GetValue("UninstallString") as string;
                                string exe = ExtractExecutablePath(uninstall);
                                if (!string.IsNullOrEmpty(exe))
                                {
                                    string dir = Path.GetDirectoryName(exe);
                                    if (!string.IsNullOrEmpty(dir))
                                    {
                                        list.Add(dir);
                                    }
                                }
                            }
                        }
                        catch
                        {
                        }
                    }
                }
            }
            catch
            {
            }
        }

        private static string ExtractExecutablePath(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return null;
            }
            string s = value.Trim();
            if (s.Length == 0)
            {
                return null;
            }
            if (s[0] == '"')
            {
                int end = s.IndexOf('"', 1);
                if (end > 1)
                {
                    return s.Substring(1, end - 1);
                }
            }
            int idx = s.IndexOf(" /", StringComparison.Ordinal);
            if (idx > 0)
            {
                return s.Substring(0, idx).Trim();
            }
            return s;
        }

        private static void AddCommonPaths(List<string> list)
        {
            try
            {
                foreach (DriveInfo drive in DriveInfo.GetDrives())
                {
                    if (drive.DriveType != DriveType.Fixed)
                    {
                        continue;
                    }
                    string root = drive.RootDirectory.FullName;
                    string[] rels = new string[]
                    {
                        Path.Combine("Game", "League of Legends"),
                        Path.Combine("Riot Games", "League of Legends"),
                        Path.Combine("Program Files", "Riot Games", "League of Legends"),
                        Path.Combine("Program Files (x86)", "Riot Games", "League of Legends"),
                        Path.Combine("WeGameApps", "英雄联盟"),
                        Path.Combine("WeGameApps", "League of Legends"),
                        Path.Combine("Program Files (x86)", "Tencent", "WeGame", "rail_apps", "英雄联盟(26)"),
                        Path.Combine("Program Files (x86)", "Tencent", "WeGame", "rail_apps", "League of Legends")
                    };
                    foreach (string rel in rels)
                    {
                        list.Add(Path.Combine(root, rel));
                    }
                }
            }
            catch
            {
            }
        }
    }

    internal static class Cleaner
    {
        public static string Run(string lolDir)
        {
            lolDir = lolDir.Trim().Trim('"');
            try
            {
                lolDir = Path.GetFullPath(lolDir);
            }
            catch
            {
            }
            if (lolDir.Length > 3)
            {
                lolDir = lolDir.TrimEnd('\\');
            }

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("游戏目录：" + lolDir);
            sb.AppendLine("开始时间：" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine();

            int errors = 0;
            errors += EmptyStep(sb, "1/5", "清空 Cross", Path.Combine(lolDir, "Cross"));
            errors += FeedbackStep(sb, lolDir);
            errors += EmptyStep(sb, "3/5", "清空 NetworkAssist", Path.Combine(lolDir, "LeagueClient", "NetworkAssist"));

            string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            if (string.IsNullOrEmpty(pf86))
            {
                pf86 = @"C:\Program Files (x86)";
            }
            errors += RemoveDirStep(sb, "4/5", "删除 yxq_nethelper", Path.Combine(pf86, "yxq_nethelper"));
            errors += RemoveDirStep(sb, "5/5", "删除 WeGameLauncher", Path.Combine(lolDir, "WeGameLauncher"));

            sb.AppendLine();
            if (errors == 0)
            {
                sb.AppendLine("全部完成，没有错误。");
            }
            else
            {
                sb.AppendLine("流程结束，但有 " + errors.ToString() + " 个错误（详见上方）。");
            }
            sb.AppendLine("结束时间：" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            return sb.ToString();
        }

        private static int EmptyStep(StringBuilder sb, string step, string title, string dir)
        {
            sb.Append("[" + step + "] " + title + "：");
            if (!Directory.Exists(dir))
            {
                sb.AppendLine("跳过（目录不存在）");
                return 0;
            }
            DeleteContext ctx = new DeleteContext();
            ctx.EmptyDirectory(dir);
            sb.AppendLine("完成（删除文件 " + ctx.FileCount.ToString() +
                          "，删除子目录 " + ctx.DirCount.ToString() +
                          "，错误 " + ctx.Errors.Count.ToString() + "）");
            AppendErrors(sb, ctx.Errors);
            return ctx.Errors.Count;
        }

        private static int FeedbackStep(StringBuilder sb, string lolDir)
        {
            sb.Append("[2/5] 替换 FeedBack.exe：");
            string dir = Path.Combine(lolDir, "LeagueClient", "FeedBack");
            if (!Directory.Exists(dir))
            {
                sb.AppendLine("跳过（目录不存在）");
                return 0;
            }

            DeleteContext ctx = new DeleteContext();
            string exe = Path.Combine(dir, "FeedBack.exe");
            if (File.Exists(exe))
            {
                ctx.DeleteFile(exe);
            }
            try
            {
                using (FileStream fs = new FileStream(exe, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                }
                sb.AppendLine("完成（已写入 0 字节 FeedBack.exe，错误 " + ctx.Errors.Count.ToString() + "）");
            }
            catch (Exception ex)
            {
                ctx.Errors.Add("无法写入空 FeedBack.exe：" + ex.Message);
                sb.AppendLine("失败");
            }
            AppendErrors(sb, ctx.Errors);
            return ctx.Errors.Count;
        }

        private static int RemoveDirStep(StringBuilder sb, string step, string title, string dir)
        {
            sb.Append("[" + step + "] " + title + "：");
            if (!Directory.Exists(dir))
            {
                sb.AppendLine("跳过（目录不存在）");
                return 0;
            }
            DeleteContext ctx = new DeleteContext();
            ctx.RemoveDirectory(dir);
            sb.AppendLine("完成（删除文件 " + ctx.FileCount.ToString() +
                          "，删除目录 " + ctx.DirCount.ToString() +
                          "，错误 " + ctx.Errors.Count.ToString() + "）");
            AppendErrors(sb, ctx.Errors);
            return ctx.Errors.Count;
        }

        private static void AppendErrors(StringBuilder sb, List<string> errors)
        {
            foreach (string err in errors)
            {
                sb.AppendLine("    ! " + err);
            }
        }

        private sealed class DeleteContext
        {
            public int FileCount;
            public int DirCount;
            public readonly List<string> Errors = new List<string>();

            public void DeleteFile(string file)
            {
                try
                {
                    File.SetAttributes(file, FileAttributes.Normal);
                    File.Delete(file);
                    FileCount++;
                }
                catch (Exception ex)
                {
                    Errors.Add("删除文件失败：" + file + "（" + ex.Message + "）");
                }
            }

            public void EmptyDirectory(string dir)
            {
                if (!Directory.Exists(dir))
                {
                    return;
                }

                string[] files;
                try
                {
                    files = Directory.GetFiles(dir);
                }
                catch (Exception ex)
                {
                    Errors.Add("枚举目录失败：" + dir + "（" + ex.Message + "）");
                    return;
                }
                foreach (string file in files)
                {
                    DeleteFile(file);
                }

                string[] dirs;
                try
                {
                    dirs = Directory.GetDirectories(dir);
                }
                catch (Exception ex)
                {
                    Errors.Add("枚举子目录失败：" + dir + "（" + ex.Message + "）");
                    return;
                }
                foreach (string sub in dirs)
                {
                    RemoveDirectory(sub);
                }
            }

            public void RemoveDirectory(string dir)
            {
                if (!Directory.Exists(dir))
                {
                    return;
                }

                try
                {
                    FileAttributes attrs = File.GetAttributes(dir);
                    if ((attrs & FileAttributes.ReparsePoint) != 0)
                    {
                        Directory.Delete(dir, false);
                        DirCount++;
                        return;
                    }
                }
                catch (Exception ex)
                {
                    Errors.Add("读取目录属性失败：" + dir + "（" + ex.Message + "）");
                    return;
                }

                EmptyDirectory(dir);
                try
                {
                    Directory.Delete(dir, false);
                    DirCount++;
                }
                catch (Exception ex)
                {
                    Errors.Add("删除目录失败：" + dir + "（" + ex.Message + "）");
                }
            }
        }
    }

    internal sealed class MainForm : Form
    {
        private readonly TextBox txtPath;
        private readonly Button btnBrowse;
        private readonly Button btnRun;
        private readonly TextBox txtLog;
        private readonly Label lblStatus;

        public MainForm()
        {
            Text = "英雄联盟清理工具 v1.0.1（管理员）";
            Font = new Font("Microsoft YaHei UI", 9F);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(560, 432);
            AutoScaleMode = AutoScaleMode.Font;

            Label lblPath = new Label();
            lblPath.Text = "游戏目录（自动检测，可手动选择）：";
            lblPath.Location = new Point(16, 18);
            lblPath.AutoSize = true;
            Controls.Add(lblPath);

            txtPath = new TextBox();
            txtPath.Location = new Point(16, 44);
            txtPath.Size = new Size(440, 26);
            Controls.Add(txtPath);

            btnBrowse = new Button();
            btnBrowse.Text = "浏览...";
            btnBrowse.Location = new Point(464, 42);
            btnBrowse.Size = new Size(80, 28);
            btnBrowse.Click += new EventHandler(btnBrowse_Click);
            Controls.Add(btnBrowse);

            lblStatus = new Label();
            lblStatus.Location = new Point(16, 78);
            lblStatus.Size = new Size(528, 42);
            Controls.Add(lblStatus);

            Label lblActions = new Label();
            lblActions.Text = "执行内容：清空 Cross、替换 FeedBack.exe 为空文件、清空 NetworkAssist、删除 yxq_nethelper、删除 WeGameLauncher。";
            lblActions.Location = new Point(16, 124);
            lblActions.Size = new Size(528, 48);
            Controls.Add(lblActions);

            btnRun = new Button();
            btnRun.Text = "开始清理";
            btnRun.Location = new Point(16, 178);
            btnRun.Size = new Size(120, 32);
            btnRun.Click += new EventHandler(btnRun_Click);
            Controls.Add(btnRun);

            Button btnExit = new Button();
            btnExit.Text = "退出";
            btnExit.Location = new Point(148, 178);
            btnExit.Size = new Size(80, 32);
            btnExit.Click += delegate { Close(); };
            Controls.Add(btnExit);

            txtLog = new TextBox();
            txtLog.Location = new Point(16, 224);
            txtLog.Size = new Size(528, 190);
            txtLog.Multiline = true;
            txtLog.ReadOnly = true;
            txtLog.ScrollBars = ScrollBars.Vertical;
            txtLog.WordWrap = true;
            txtLog.Font = new Font("Consolas", 9F);
            Controls.Add(txtLog);

            string detected = LolPaths.Detect();
            if (!string.IsNullOrEmpty(detected))
            {
                txtPath.Text = detected;
                lblStatus.Text = "已自动检测到安装目录。确认无误后点击“开始清理”。";
                lblStatus.ForeColor = Color.DarkGreen;
            }
            else
            {
                lblStatus.Text = "没有自动检测到英雄联盟安装目录，请点击“浏览...”手动选择（包含 LeagueClient、Cross 等文件夹的游戏根目录）。";
                lblStatus.ForeColor = Color.DarkRed;
            }
        }

        private void btnBrowse_Click(object sender, EventArgs e)
        {
            using (FolderBrowserDialog dlg = new FolderBrowserDialog())
            {
                dlg.Description = "选择英雄联盟安装目录（包含 LeagueClient、Cross 等文件夹）";
                dlg.ShowNewFolderButton = false;
                string current = txtPath.Text.Trim().Trim('"');
                if (Directory.Exists(current))
                {
                    dlg.SelectedPath = current;
                }
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    txtPath.Text = dlg.SelectedPath;
                    if (LolPaths.IsValid(dlg.SelectedPath))
                    {
                        lblStatus.Text = "目录有效。点击“开始清理”执行。";
                        lblStatus.ForeColor = Color.DarkGreen;
                    }
                    else
                    {
                        lblStatus.Text = "警告：这个目录看起来不是英雄联盟安装目录（未找到 LeagueClient\\LeagueClient.exe），执行前会再次确认。";
                        lblStatus.ForeColor = Color.DarkOrange;
                    }
                }
            }
        }

        private async void btnRun_Click(object sender, EventArgs e)
        {
            string input = txtPath.Text.Trim().Trim('"');
            if (input.Length == 0)
            {
                MessageBox.Show(this, "请先选择英雄联盟安装目录。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string lolDir;
            try
            {
                lolDir = Path.GetFullPath(input);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "目录路径无效：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            if (!Directory.Exists(lolDir))
            {
                MessageBox.Show(this, "目录不存在：" + lolDir, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            if (!LolPaths.IsValid(lolDir))
            {
                DirectoryInfo parent = Directory.GetParent(lolDir);
                if (parent != null && LolPaths.IsValid(parent.FullName))
                {
                    lolDir = parent.FullName;
                    txtPath.Text = lolDir;
                }
                else
                {
                    DialogResult proceed = MessageBox.Show(
                        this,
                        "在所选目录下没有找到 LeagueClient\\LeagueClient.exe。\n\n这看起来可能不是英雄联盟安装目录，继续可能会删除无关文件。\n\n仍要继续吗？",
                        "目录未通过校验",
                        MessageBoxButtons.YesNo,
                        MessageBoxIcon.Warning,
                        MessageBoxDefaultButton.Button2);
                    if (proceed != DialogResult.Yes)
                    {
                        return;
                    }
                }
            }
            else
            {
                txtPath.Text = lolDir;
            }

            if (!IsAdministrator())
            {
                MessageBox.Show(
                    this,
                    "需要以管理员身份运行才能删除这些文件。\n请右键程序选择“以管理员身份运行”。",
                    "权限不足",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                return;
            }

            string running = LolPaths.FindRunningProcesses(lolDir);
            if (running != null)
            {
                MessageBox.Show(
                    this,
                    "检测到英雄联盟相关进程仍在运行：\n\n" + running + "\n\n请先完全退出游戏和启动器后再试。",
                    "请先退出游戏",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            string confirm =
                "将要执行以下操作：\n\n" +
                "目录：" + lolDir + "\n\n" +
                "1. 清空 Cross 文件夹\n" +
                "2. 将 LeagueClient\\FeedBack\\FeedBack.exe 替换为 0 字节文件\n" +
                "3. 清空 LeagueClient\\NetworkAssist 文件夹\n" +
                "4. 删除 C:\\Program Files (x86)\\yxq_nethelper\n" +
                "5. 删除 WeGameLauncher 文件夹\n\n" +
                "这些文件会被永久删除（不会进回收站），游戏更新后可能会被重新下载。\n\n确定继续吗？";
            if (MessageBox.Show(this, confirm, "确认清理", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            {
                return;
            }

            btnRun.Enabled = false;
            btnBrowse.Enabled = false;
            txtLog.Text = "正在处理，请稍候...\r\n";
            this.UseWaitCursor = true;
            try
            {
                string report = await Task.Run(() => Cleaner.Run(lolDir));
                txtLog.Text = report;
                txtLog.SelectionStart = 0;
                MessageBox.Show(this, "处理完成，详情见窗口下方记录。", "完成", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                txtLog.Text = "发生未处理的错误：" + ex.Message;
                MessageBox.Show(this, "发生错误：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                btnRun.Enabled = true;
                btnBrowse.Enabled = true;
                this.UseWaitCursor = false;
            }
        }

        private static bool IsAdministrator()
        {
            try
            {
                WindowsIdentity identity = WindowsIdentity.GetCurrent();
                WindowsPrincipal principal = new WindowsPrincipal(identity);
                return principal.IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch
            {
                return false;
            }
        }
    }
}
