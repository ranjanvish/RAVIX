using System;
using System.IO;
using System.Text;
using System.Security.Cryptography;
using Microsoft.Win32;

public static class PremiereCepAutoDeployer
{
    public const string DefaultExtensionFolderName = "RAVIXStudio";
    public static string LastDeployedUtc = "NEVER";
    public static string LastDeployedJsxSha256 = "NONE";
    public static string LastUserCepPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Adobe\CEP\extensions\RAVIXStudio");

    public static int EnsureCsxsPlayerDebugModeRegistry()
    {
        int enabled = 0;
        for (int version = 8; version <= 16; version++)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Adobe\CSXS." + version))
                    if (key != null && Convert.ToString(key.GetValue("PlayerDebugMode", "")) == "1") enabled++;
            }
            catch { }
        }
        return enabled;
    }

    public static string SyncCepExtensionFiles(string sourceCepFolder, string extensionFolderName)
    {
        string exactName = DefaultExtensionFolderName;
        string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Adobe\CEP\extensions");
        string destination = Path.Combine(root, exactName);
        LastUserCepPath = destination;
        if (string.IsNullOrEmpty(sourceCepFolder) || !Directory.Exists(sourceCepFolder))
            return "{\"ok\":false,\"error\":\"SOURCE_CEP_FOLDER_MISSING\"}";
        DirectoryInfo destinationInfo = new DirectoryInfo(destination);
        if (destinationInfo.Exists && (destinationInfo.Attributes & FileAttributes.ReparsePoint) != 0)
        {
            string manifestPath = Path.Combine(destination, @"CSXS\manifest.xml");
            string linkedJsx = Path.Combine(destination, @"jsx\premiere_god_v7.jsx");
            if (!File.Exists(manifestPath) || !File.Exists(linkedJsx))
                return "{\"ok\":false,\"error\":\"LINKED_CEP_PANEL_INCOMPLETE\"}";
            LastDeployedJsxSha256 = ComputeFileSha256(linkedJsx);
            LastDeployedUtc = DateTime.UtcNow.ToString("o");
            return "{\"ok\":true,\"filesCopied\":0,\"linked\":true}";
        }
        Directory.CreateDirectory(destination);
        int copied = string.Equals(Path.GetFullPath(sourceCepFolder).TrimEnd('\\'), Path.GetFullPath(destination).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)
            ? 0 : CopyDirectoryRecursive(sourceCepFolder, destination);
        EnsureManifestXmlExists(destination);
        string jsx = Path.Combine(destination, @"jsx\premiere_god_v7.jsx");
        LastDeployedJsxSha256 = File.Exists(jsx) ? ComputeFileSha256(jsx) : "MISSING";
        LastDeployedUtc = DateTime.UtcNow.ToString("o");
        return "{\"ok\":true,\"deployedUtc\":" + PremiereInstantSyncBridge.ToJsonStringLiteral(LastDeployedUtc) +
            ",\"destPath\":" + PremiereInstantSyncBridge.ToJsonStringLiteral(destination) +
            ",\"filesCopied\":" + copied + ",\"jsxSha256\":" + PremiereInstantSyncBridge.ToJsonStringLiteral(LastDeployedJsxSha256) + "}";
    }

    public static void EnsureManifestXmlExists(string extensionRootDir)
    {
        string manifest = Path.Combine(extensionRootDir, @"CSXS\manifest.xml");
        if (File.Exists(manifest)) return;
        Directory.CreateDirectory(Path.GetDirectoryName(manifest));
        File.WriteAllText(manifest,
            "<?xml version=\"1.0\" encoding=\"UTF-8\"?><ExtensionManifest Version=\"11.0\" ExtensionBundleId=\"com.ravix.studio\" ExtensionBundleVersion=\"8.0.0\" ExtensionBundleName=\"RAVIX Studio\"><ExtensionList><Extension Id=\"com.ravix.studio\" Version=\"8.0.0\"/></ExtensionList><ExecutionEnvironment><HostList><Host Name=\"PPRO\" Version=\"[14.0,99.9]\"/></HostList><LocaleList><Locale Code=\"All\"/></LocaleList><RequiredRuntimeList><RequiredRuntime Name=\"CSXS\" Version=\"11.0\"/></RequiredRuntimeList></ExecutionEnvironment><DispatchInfoList><Extension Id=\"com.ravix.studio\"><DispatchInfo><Resources><MainPath>./index.html</MainPath><ScriptPath>./jsx/host.jsx</ScriptPath><CEFCommandLine><Parameter>--enable-nodejs</Parameter><Parameter>--mixed-context</Parameter></CEFCommandLine></Resources><Lifecycle><AutoVisible>true</AutoVisible></Lifecycle><UI><Type>Panel</Type><Menu>RAVIX Studio</Menu><Geometry><Size><Height>320</Height><Width>440</Width></Size></Geometry></UI></DispatchInfo></Extension></DispatchInfoList></ExtensionManifest>".Replace("8.0.0", RAVIX.VersionManager.CurrentVersion), new UTF8Encoding(false));
    }

    public static string HotReloadJsxInRunningPremiere(string sourceCepFolder, string extensionFolderName)
    {
        string sync = SyncCepExtensionFiles(sourceCepFolder, extensionFolderName);
        if (sync.IndexOf("\"ok\":false", StringComparison.Ordinal) >= 0) return sync;
        string jsx = Path.Combine(LastUserCepPath, @"jsx\host.jsx");
        if (!File.Exists(jsx)) return "{\"ok\":false,\"error\":\"JSX_NOT_DEPLOYED\"}";
        string script = "(function(){ $.evalFile(new File(" + PremiereInstantSyncBridge.ToJsonStringLiteral(jsx.Replace('\\', '/')) + ")); return " +
            "PremiereGodV7.executeInstantDictionaryAction('{\"action\":\"eye\"}'); })()";
        return PremiereInstantSyncBridge.ExecuteJsxSynchronously(script, "hot_reload_jsx", 0, 4500);
    }

    public static string RunTenPointSelfTest()
    {
        string jsx = Path.Combine(LastUserCepPath, @"jsx\premiere_god_v7.jsx");
        string manifest = Path.Combine(LastUserCepPath, @"CSXS\manifest.xml");
        string client = Path.Combine(LastUserCepPath, @"js\main.js");
        string csInterface = Path.Combine(LastUserCepPath, @"js\CSInterface.js");
        bool panelLive = PremiereInstantSyncBridge.IsPanelLive || RAVIX.PremiereEngine.IsPremierePanelLive();
        bool brain = PremiereBrainEncyclopedia.GetMatrixBrainManual("all").Length > 10000;
        string hash = File.Exists(jsx) ? ComputeFileSha256(jsx) : "MISSING";
        bool ready = panelLive && brain && EnsureCsxsPlayerDebugModeRegistry() > 0 &&
            File.Exists(manifest) && File.Exists(jsx) && File.Exists(client) && File.Exists(csInterface) &&
            PremiereInstantSyncBridge.LastEyeUpdateUtc != DateTime.MinValue;
        return "{\"ok\":" + (ready ? "true" : "false") + ",\"suite\":\"Premiere Neural Cortex\",\"checks\":{\"1_csxsDebugEnabled\":" +
            (EnsureCsxsPlayerDebugModeRegistry() > 0 ? "true" : "false") +
            ",\"2_cepFolderDeployed\":" + (Directory.Exists(LastUserCepPath) ? "true" : "false") +
            ",\"3_manifestPresent\":" + (File.Exists(manifest) ? "true" : "false") +
            ",\"4_jsxPresent\":" + (File.Exists(jsx) ? "true" : "false") +
            ",\"5_clientPresent\":" + (File.Exists(client) && File.Exists(csInterface) ? "true" : "false") +
            ",\"6_brainLoaded\":" + (brain ? "true" : "false") +
            ",\"7_panelConnected\":" + (panelLive ? "true" : "false") +
            ",\"8_eyeObserved\":" + (PremiereInstantSyncBridge.LastEyeUpdateUtc != DateTime.MinValue ? "true" : "false") +
            ",\"9_tasksExecuted\":" + PremiereInstantSyncBridge.TotalTasksExecuted +
            ",\"10_tasksTimedOut\":" + PremiereInstantSyncBridge.TotalTasksTimedOut +
            "},\"jsxSha256\":" + PremiereInstantSyncBridge.ToJsonStringLiteral(hash) + "}";
    }

    private static int CopyDirectoryRecursive(string source, string destination)
    {
        int copied = 0;
        Directory.CreateDirectory(destination);
        foreach (string file in Directory.GetFiles(source))
        {
            File.Copy(file, Path.Combine(destination, Path.GetFileName(file)), true);
            copied++;
        }
        foreach (string dir in Directory.GetDirectories(source))
            copied += CopyDirectoryRecursive(dir, Path.Combine(destination, Path.GetFileName(dir)));
        return copied;
    }

    private static string ComputeFileSha256(string file)
    {
        using (FileStream stream = File.OpenRead(file))
        using (SHA256 sha = SHA256.Create())
        {
            byte[] digest = sha.ComputeHash(stream);
            StringBuilder text = new StringBuilder();
            for (int i = 0; i < 8; i++) text.AppendFormat("{0:x2}", digest[i]);
            return text.ToString();
        }
    }
}
