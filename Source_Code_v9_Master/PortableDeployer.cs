using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;

namespace RAVIX
{
    public static class PortableDeployer
    {
        public static readonly string AppTitle = "RAVIX";
        public static readonly string BaseDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        public static readonly string MasterExePath = Assembly.GetExecutingAssembly().Location;
        public static readonly string DataDir = ResolveDataDir();
        public static readonly string EngineHiddenDir = Path.Combine(DataDir, "engine_src");
        public static string BrowserExtensionDir = "";
        public static string ModelSetupPath = "";
        public static string LastError = "";

        private static string ResolveDataDir()
        {
            string requested = Environment.GetEnvironmentVariable("RAVIX_DATA_DIR");
            if (!string.IsNullOrEmpty(requested) && Path.IsPathRooted(requested)) return Path.GetFullPath(requested);
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RAVIX");
        }

        public static void EnsureSelfContainedEnvironment()
        {
            LastError = "";
            try
            {
                Directory.CreateDirectory(DataDir);
                Directory.CreateDirectory(EngineHiddenDir);
                try { File.SetAttributes(EngineHiddenDir, File.GetAttributes(EngineHiddenDir) | FileAttributes.Hidden); } catch { }

                string existingModels = Path.Combine(BaseDir, "RAVIX AI Models");
                AiEngineManager.GlobalModelsRoot = Directory.Exists(existingModels) ? existingModels : Path.Combine(DataDir, "RAVIX AI Models");
                Directory.CreateDirectory(AiEngineManager.GlobalModelsRoot);

                string existingVox = Path.Combine(BaseDir, "vox-doc");
                AiEngineManager.VoxDocRoot = Directory.Exists(existingVox) ? existingVox : Path.Combine(DataDir, "vox-doc");
                ExtractMissing("RAVIX.VoxDoc", AiEngineManager.VoxDocRoot);

                string existingExtension = Path.Combine(BaseDir, "extension");
                BrowserExtensionDir = File.Exists(Path.Combine(existingExtension, "manifest.json")) ? existingExtension : Path.Combine(DataDir, "extension");
                ExtractMissing("RAVIX.Extension", BrowserExtensionDir);

                string existingSetup = Path.Combine(BaseDir, "model_setup.py");
                ModelSetupPath = File.Exists(existingSetup) ? existingSetup : Path.Combine(EngineHiddenDir, "model_setup.py");
                if (!File.Exists(ModelSetupPath))
                {
                    using (Stream source = OpenResource("RAVIX.ModelSetup"))
                    using (FileStream target = File.Create(ModelSetupPath)) source.CopyTo(target);
                }

                AiEngineManager.InitializeCatalog();
                string cepManifest = Path.Combine(PremiereEngine.CepExtensionDir, @"CSXS\manifest.xml");
                if (!PremiereEngine.IsCepInstalled() || !File.ReadAllText(cepManifest).Contains("RAVIX"))
                {
                    string status = PremiereEngine.InstallPremiereCepExtension();
                    if (!status.StartsWith("SUCCESS:", StringComparison.Ordinal)) throw new InvalidOperationException(status);
                }
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
                try { File.WriteAllText(Path.Combine(EngineHiddenDir, "bootstrap-error.txt"), ex.ToString()); } catch { }
            }
        }

        private static Stream OpenResource(string name)
        {
            Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
            if (stream == null) throw new FileNotFoundException("Embedded resource missing: " + name);
            return stream;
        }

        private static void ExtractMissing(string resourceName, string targetRoot)
        {
            Directory.CreateDirectory(targetRoot);
            string root = Path.GetFullPath(targetRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            using (Stream source = OpenResource(resourceName))
            using (ZipArchive archive = new ZipArchive(source, ZipArchiveMode.Read))
            {
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    string relative = entry.FullName.Replace('/', Path.DirectorySeparatorChar);
                    string destination = Path.GetFullPath(Path.Combine(targetRoot, relative));
                    if (!destination.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("Embedded archive contains an invalid path");
                    if (string.IsNullOrEmpty(entry.Name)) { Directory.CreateDirectory(destination); continue; }
                    if (File.Exists(destination)) continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(destination));
                    using (Stream input = entry.Open())
                    using (FileStream output = File.Create(destination)) input.CopyTo(output);
                }
            }
        }
    }
}
