using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Diagnostics;
using System.Windows.Forms;

class Setup {
    [STAThread] static int Main(string[] args) {
        try {
            bool extract = args.Length == 2 && args[0] == "--extract";
            if (args.Length != 0 && !extract) throw new Exception("Usage: setup.exe [--extract EMPTY_DIRECTORY]");
            if (!extract && MessageBox.Show("Install RAVIX for this Windows user? Close RAVIX and agent connections first. Browser login and optional AI models require separate setup.", "RAVIX Setup", MessageBoxButtons.OKCancel) != DialogResult.OK) return 0;
            string target = extract ? Path.GetFullPath(args[1]) : Path.Combine(Path.GetTempPath(), "RAVIX-Setup-" + Guid.NewGuid().ToString("N"));
            if (Directory.Exists(target) && Directory.GetFileSystemEntries(target).Length > 0) throw new Exception("Extraction directory must be empty.");
            Directory.CreateDirectory(target);
            string root = target.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("RAVIX.Payload"))
            using (ZipArchive zip = new ZipArchive(stream, ZipArchiveMode.Read)) {
                foreach (ZipArchiveEntry entry in zip.Entries) {
                    string path = Path.GetFullPath(Path.Combine(root, entry.FullName.Replace('/', Path.DirectorySeparatorChar)));
                    if (!path.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new Exception("Invalid archive path.");
                    if (String.IsNullOrEmpty(entry.Name)) { Directory.CreateDirectory(path); continue; }
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    using (Stream input = entry.Open()) using (Stream output = File.Create(path)) input.CopyTo(output);
                }
            }
            if (extract) return 0;
            ProcessStartInfo info = new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -File \"" + Path.Combine(target, "Install.ps1") + "\"");
            info.UseShellExecute = false;
            using (Process p = Process.Start(info)) { p.WaitForExit(); if (p.ExitCode != 0) throw new Exception("Installation failed. Details remain in " + target); }
            MessageBox.Show("RAVIX installed. Open the Start Menu shortcut. Follow GETTING_STARTED.txt for Flow, Speech, MCP and optional models.", "RAVIX Setup");
            return 0;
        } catch (Exception e) {
            if (args.Length == 0) MessageBox.Show(e.Message, "RAVIX Setup failed");
            Console.Error.WriteLine(e); return 1;
        }
    }
}
