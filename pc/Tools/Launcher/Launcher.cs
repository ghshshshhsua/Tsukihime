using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("月姫 -A piece of blue glass moon-")]
[assembly: System.Reflection.AssemblyProduct("月姫 -A piece of blue glass moon-")]
[assembly: System.Reflection.AssemblyDescription("PC版起動・画面設定")]

namespace Moonlit.Launcher
{
    public sealed class Settings
    {
        public int width = 2560, height = 1440;
        public string mode = "windowed", language = "ja";
        public void Validate()
        {
            bool found = false;
            foreach (int[] size in Program.Sizes) if (width == size[0] && height == size[1]) found = true;
            if (!found) throw new InvalidDataException("不支持的分辨率，请打开“ゲーム設定”重新设置。");
            if (mode != "windowed" && mode != "borderless") throw new InvalidDataException("无效的窗口模式。");
            if (language != "ja" && language != "zh-Hans") throw new InvalidDataException("无效的游戏语言。");
        }
    }

    internal static class Program
    {
        internal const string ProductTitle = "月姫 -A piece of blue glass moon-";
        internal static string DefaultOperation(string executable)
        { return Path.GetFileNameWithoutExtension(executable) == "月姫" ? "--launch" : "--configure"; }
        internal static bool IsPackedProject(string project)
        { return Directory.Exists(Path.Combine(project, "Runtime")) || (string.Equals(Path.GetFullPath(project).TrimEnd(Path.DirectorySeparatorChar), AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase) && (Path.GetFileNameWithoutExtension(Application.ExecutablePath) == "月姫" || Path.GetFileNameWithoutExtension(Application.ExecutablePath) == "ゲーム設定")); }
        internal static readonly int[][] Sizes = { new[] {1280,720}, new[] {1600,900}, new[] {1920,1080}, new[] {2560,1440}, new[] {3840,2160} };
        internal static readonly JavaScriptSerializer Json = new JavaScriptSerializer();
        internal const string ChineseLanguage = "zh-Hans";
        internal static string ChineseManifestPath(string project) { string official=Path.Combine(project,"Mods","OfficialChinese","mod.json");return File.Exists(official)?official:Path.Combine(project,"Mods","CHS231","mod.json"); }
        internal static Dictionary<string,object> ChinesePatch(string project)
        {
            string path=ChineseManifestPath(project), package=Path.Combine(Path.GetDirectoryName(path),"mod.pak");
            if(!File.Exists(path))return null;
            if((File.GetAttributes(Path.GetDirectoryName(path))&FileAttributes.ReparsePoint)!=0 || (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
                throw new InvalidDataException("汉化 Mod 目录或配置不能是文件链接。");
            if(new FileInfo(path).Length>65536)throw new InvalidDataException("汉化 Mod 配置过大。");
            var patch=Json.DeserializeObject(File.ReadAllText(path,Encoding.UTF8)) as Dictionary<string,object>;
            if(patch==null || !patch.ContainsKey("format") || Convert.ToInt32(patch["format"])!=1 || !patch.ContainsKey("id") || ((patch["id"] as string)!="tsukihime.chs231"&&(patch["id"] as string)!="tsukihime.official.zhHans") || !patch.ContainsKey("language") || (patch["language"] as string)!=ChineseLanguage || !patch.ContainsKey("enabled") || !(patch["enabled"] is bool))
                throw new InvalidDataException("汉化 Mod 配置无效，请恢复完整的 PC 汉化 Mod。");
            if(!File.Exists(package))throw new FileNotFoundException("汉化 Mod 数据缺失，请恢复 mod.pak。",package);
            if((File.GetAttributes(package)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("汉化 Mod 数据不能是文件链接。");
            using(var file=File.OpenRead(package))
            {
                byte[] magic=new byte[8];if(file.Length<76 || file.Read(magic,0,8)!=8 || Encoding.ASCII.GetString(magic)!="TSUKIPK2")throw new InvalidDataException("汉化 Mod 数据格式无效。");
            }
            return patch;
        }
        internal static string EffectiveLanguage(string project)
        {var patch=ChinesePatch(project);return patch!=null&&(bool)patch["enabled"]?ChineseLanguage:"ja";}
        internal static void WriteAtomic(string path,byte[] bytes)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{File.WriteAllBytes(temp,bytes);if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);}
            finally{if(File.Exists(temp))File.Delete(temp);}
        }
        internal static void SaveGameSettings(string project,string configuration,Settings settings)
        {
            settings.Validate();var patch=ChinesePatch(project);
            if(settings.language==ChineseLanguage&&patch==null)throw new InvalidOperationException("未安装 PC 汉化 Mod，无法选择简体中文。");
            string path=ChineseManifestPath(project);byte[] original=null;
            bool change=patch!=null&&(bool)patch["enabled"]!=(settings.language==ChineseLanguage);
            if(change)
            {
                original=File.ReadAllBytes(path);patch["enabled"]=settings.language==ChineseLanguage;
                WriteAtomic(path,new UTF8Encoding(false).GetBytes(Json.Serialize(patch)));
            }
            try{Save(configuration,settings);}
            catch(Exception error)
            {
                if(change)try{WriteAtomic(path,original);}catch(Exception rollback){throw new IOException("显示配置保存失败，汉化开关也未能恢复，请检查文件权限。\n"+rollback.Message,error);}
                throw;
            }
        }
        // DEVMODEW has a fixed 220-byte Windows ABI (including its unions).
        [StructLayout(LayoutKind.Explicit, Size=220)]
        struct DisplayMode
        {
            [FieldOffset(68)] public ushort size;
            [FieldOffset(172)] public uint width;
            [FieldOffset(176)] public uint height;
        }
        [DllImport("user32.dll", CharSet=CharSet.Unicode, ExactSpelling=true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool EnumDisplaySettingsW(string device, int mode, ref DisplayMode settings);
        internal static Size PhysicalDesktop()
        {
            // Unlike Screen.Bounds, ENUM_CURRENT_SETTINGS is never DPI-virtualized.
            var screen=Screen.PrimaryScreen;
            var mode=new DisplayMode {size=(ushort)Marshal.SizeOf(typeof(DisplayMode))};
            if(screen==null || !EnumDisplaySettingsW(screen.DeviceName,-1,ref mode) || mode.width==0 || mode.height==0)
                throw new InvalidOperationException("无法读取主显示器的实际像素尺寸，请检查显示器连接后重试。");
            return new Size(checked((int)mode.width),checked((int)mode.height));
        }
        internal static string ConfigPath(string project) { return IsPackedProject(project) ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Moonlit", "Launcher", "Settings.json") : Path.Combine(project, "Moonlit.Launcher.json"); }
        internal static Settings Load(string path)
        {
            if (!File.Exists(path)) return new Settings();
            Settings result = Json.Deserialize<Settings>(File.ReadAllText(path, Encoding.UTF8));
            if (result == null) throw new InvalidDataException("启动器配置为空。");
            result.Validate(); return result;
        }
        internal static void Save(string path, Settings settings)
        {
            settings.Validate(); Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))); string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, Json.Serialize(settings), new UTF8Encoding(false));
                if (File.Exists(path)) File.Replace(temp, path, null); else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
        // Windows CommandLineToArgvW / CRT quoting; includes trailing backslashes.
        internal static string Quote(string value)
        {
            StringBuilder b = new StringBuilder("\""); int slashes = 0;
            foreach (char c in value)
            {
                if (c == '\\') { slashes++; continue; }
                if (c == '"') { b.Append('\\', slashes * 2 + 1); b.Append(c); }
                else { b.Append('\\', slashes); b.Append(c); }
                slashes = 0;
            }
            b.Append('\\', slashes * 2); b.Append('"'); return b.ToString();
        }
        internal static string[] Arguments(string project, Settings settings)
        {
            settings.Validate();
            List<string> result = new List<string> { "-screen-width", settings.width.ToString(), "-screen-height", settings.height.ToString(), "-screen-fullscreen", settings.mode == "borderless" ? "1" : "0" };
            if (!IsPackedProject(project)) result.Insert(0, "--moonlit-content=" + Path.Combine(project, "ExternalContent", "FullStory"));
            if (settings.mode == "borderless") { result.Add("-window-mode"); result.Add("borderless"); }
            return result.ToArray();
        }
        internal static ProcessStartInfo StartInfo(string project, Settings settings)
        {
            string[] args = Arguments(project, settings); string[] quoted = Array.ConvertAll(args, Quote);
            return new ProcessStartInfo { FileName = IsPackedProject(project) ? Path.Combine(project, "Runtime", "Tsukihime.exe") : Path.Combine(project, "Builds", "FullStoryCandidate", "Moonlit-FullStory.exe"), Arguments = string.Join(" ", quoted), WorkingDirectory = project, UseShellExecute = false };
        }
        internal static void Launch(string project, Settings settings)
        {
            Size desktop = PhysicalDesktop();
            if (!FitsDesktop(settings, desktop.Width, desktop.Height))
                throw new InvalidOperationException("所选窗口分辨率超过当前主显示器的 " + desktop.Width + " × " + desktop.Height + "。游戏会将它缩小；请选择显示器支持的分辨率，或连接对应分辨率的显示器后再启动。");
            ProcessStartInfo info = StartInfo(project, settings);
            if (!File.Exists(info.FileName)) throw new FileNotFoundException("游戏程序缺失，请恢复完整游戏文件。", info.FileName);
            string content = IsPackedProject(project) ? Path.Combine(project, "Runtime", "Tsukihime_Data", "StreamingAssets", "game.pak") : Path.Combine(project, "ExternalContent", "FullStory", "chapter.json");
            if (!File.Exists(content)) throw new FileNotFoundException("游戏数据缺失，请恢复完整游戏文件。", content);
            Process.Start(info);
        }
        internal static bool FitsDesktop(Settings settings, int width, int height)
        { return settings.mode == "borderless" || settings.width <= width && settings.height <= height; }
        [STAThread]
        static int Main(string[] args)
        {
            string project = AppDomain.CurrentDomain.BaseDirectory, operation = DefaultOperation(Application.ExecutablePath), output = null;
            try
            {
                for (int i = 0; i < args.Length; i++)
                {
                    if (args[i] == "--project") { project = args[++i]; continue; }
                    if (args[i] == "--self-test" || args[i] == "--describe-launch") { operation = args[i]; output = args[++i]; continue; }
                    if (args[i] == "--launch" || args[i] == "--configure") { operation = args[i]; continue; }
                    throw new ArgumentException("未知参数: " + args[i]);
                }
                project = Path.GetFullPath(project);
                if (operation == "--self-test") return SelfTest(project, Path.GetFullPath(output));
                Settings settings; string configWarning = null;
                try { settings = Load(ConfigPath(project)); }
                catch (Exception)
                {
                    if (operation != "--configure") throw;
                    settings = new Settings(); configWarning = "现有配置无法读取；显示默认值，点击保存才会替换原配置。";
                }
                if (operation == "--describe-launch")
                {
                    ProcessStartInfo info = StartInfo(project, settings);
                    Size desktop=PhysicalDesktop();
                    File.WriteAllText(output, Json.Serialize(new { executable = info.FileName, arguments = Arguments(project, settings), commandLine = info.Arguments, workingDirectory = info.WorkingDirectory, settings = settings, effectiveLanguage = EffectiveLanguage(project), physicalDesktop = desktop, fitsDesktop = FitsDesktop(settings,desktop.Width,desktop.Height), playerExists = File.Exists(info.FileName), noProcessStarted = true }), Encoding.UTF8); return 0;
                }
                if (operation == "--launch") { Launch(project, settings); return 0; }
                Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new SettingsForm(project, settings, configWarning)); return 0;
            }
            catch (Exception error)
            {
                if (operation == "--self-test" || operation == "--describe-launch")
                { if (output != null) File.WriteAllText(output, Json.Serialize(new { passed = false, error = error.ToString() }), Encoding.UTF8); }
                else MessageBox.Show(error.Message, ProductTitle, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
        }
        [DllImport("shell32.dll", CharSet=CharSet.Unicode)] static extern IntPtr CommandLineToArgvW(string commandLine, out int argc);
        [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr memory);
        [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
        static string[] Split(string command)
        {
            int count; IntPtr memory = CommandLineToArgvW(command, out count);
            if (memory == IntPtr.Zero) throw new InvalidOperationException("CommandLineToArgvW failed");
            try { string[] result = new string[count]; for (int i=0; i<count; i++) result[i] = Marshal.PtrToStringUni(Marshal.ReadIntPtr(memory, i * IntPtr.Size)); return result; }
            finally { LocalFree(memory); }
        }
        static int SelfTest(string project, string report)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(report));
            string fixture = Path.Combine(Path.GetDirectoryName(report), "packed-fixture-" + Guid.NewGuid().ToString("N"));
            string temp = Path.Combine(Path.GetDirectoryName(report), "launcher-fixture-" + Guid.NewGuid().ToString("N") + ".json");
            List<string> checks = new List<string>();
            Action<bool,string> check = delegate(bool ok, string name) { if (!ok) throw new InvalidOperationException(name); checks.Add(name); };
            try
            {
                Directory.CreateDirectory(Path.Combine(fixture,"Runtime"));
                check(DefaultOperation("月姫.exe")=="--launch","Product defaults to direct launch");
                check(DefaultOperation("ゲーム設定.exe")=="--configure","Settings defaults to configuration");
                check(DefaultOperation("Moonlit-Launcher.exe")=="--configure","Developer launcher behavior preserved");
                check(IsPackedProject(fixture),"Packed layout detected");
                ProcessStartInfo packedInfo=StartInfo(fixture,new Settings());
                check(packedInfo.FileName==Path.Combine(fixture,"Runtime","Tsukihime.exe"),"Packed executable path");
                check(!packedInfo.Arguments.Contains("moonlit-content") && !packedInfo.Arguments.Contains("ExternalContent"),"Packed runtime discovers archive without loose content argument");
                check(!packedInfo.UseShellExecute && packedInfo.WorkingDirectory==fixture,"Packed launch uses process directly");
                check(ConfigPath(fixture).StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),StringComparison.OrdinalIgnoreCase),"Product settings stored outside install folder");
                check(ConfigPath(project)==(IsPackedProject(project) ? ConfigPath(fixture) : Path.Combine(project,"Moonlit.Launcher.json")),"Developer configuration remains compatible");
                Size physical=PhysicalDesktop(), logical=Screen.PrimaryScreen.Bounds.Size;
                check(physical.Width>0 && physical.Height>0,"Current physical display mode available");
                // Exercise the real Windows API under both contexts; mocked desktop
                // sizes alone missed the user's125% scaling regression.
                IntPtr prior=SetThreadDpiAwarenessContext(new IntPtr(-1));
                Size unawarePhysical, unawareMetrics, awarePhysical, awareMetrics;
                check(prior!=IntPtr.Zero,"DPI-unaware test context entered");
                try
                {
                    unawarePhysical=PhysicalDesktop();unawareMetrics=new Size(GetSystemMetrics(0),GetSystemMetrics(1));
                    check(SetThreadDpiAwarenessContext(new IntPtr(-4))!=IntPtr.Zero,"Per-monitor DPI-aware test context entered");
                    awarePhysical=PhysicalDesktop();awareMetrics=new Size(GetSystemMetrics(0),GetSystemMetrics(1));
                }
                finally {SetThreadDpiAwarenessContext(prior);}
                check(unawarePhysical==physical && awarePhysical==physical,"Physical display query independent of DPI virtualization");
                check(awareMetrics==physical,"Physical mode matches DPI-aware desktop metrics");
                check(FitsDesktop(new Settings{width=physical.Width,height=physical.Height},physical.Width,physical.Height),"Matching physical window accepted despite logical desktop size");
                Settings defaults = Load(temp); check(defaults.width==2560 && defaults.height==1440 && defaults.mode=="windowed" && defaults.language=="ja", "Default 2560x1440/windowed/Japanese");
                foreach (int[] size in Sizes) foreach (string mode in new[] {"windowed","borderless"})
                {
                    Settings value = new Settings {width=size[0],height=size[1],mode=mode}; Save(temp,value); Settings loaded=Load(temp);
                    check(loaded.width==size[0] && loaded.height==size[1] && loaded.mode==mode, "Atomic config roundtrip " + size[0] + " " + mode);
                    string fakeProject = Path.Combine(project,"中文 空格 & special"); ProcessStartInfo info=StartInfo(fakeProject,loaded);
                    string[] split=Split(Quote(info.FileName)+" "+info.Arguments), expected=Arguments(fakeProject,loaded);
                    check(split.Length==expected.Length+1 && split[0]==info.FileName, "Unicode executable quote " + size[0] + " " + mode);
                    for(int i=0;i<expected.Length;i++) check(split[i+1]==expected[i], "Argument " + i + " " + size[0] + " " + mode);
                    check(!info.UseShellExecute && info.WorkingDirectory==fakeProject, "Direct process/no shell " + size[0] + " " + mode);
                }
                foreach (string tricky in new[] {"C:\\中文 空格\\", "a\\\"b", "", "&%PATH%$(test)"}) check(Split("dummy.exe "+Quote(tricky))[1]==tricky,"Quote edge: "+tricky);
                bool rejected=false;try{new Settings{language="zh"}.Validate();}catch(InvalidDataException){rejected=true;}check(rejected,"Unknown language code rejected");
                rejected=false;try{new Settings{width=1024,height=768}.Validate();}catch(InvalidDataException){rejected=true;}check(rejected,"Unsupported aspect rejected");
                rejected=false;try{new Settings{mode="exclusive"}.Validate();}catch(InvalidDataException){rejected=true;}check(rejected,"Unknown mode rejected");
                check(FitsDesktop(new Settings(),2560,1440),"Default 1440p window fits matching primary display");
                check(!FitsDesktop(new Settings(),1920,1080),"Default 1440p window rejected on smaller primary display");
                check(!FitsDesktop(new Settings{width=3840,height=2160},2560,1440),"4K window request rejected on 1440p primary display");
                check(FitsDesktop(new Settings{width=3840,height=2160},3840,2160),"4K window accepted on matching primary display");
                check(FitsDesktop(new Settings{width=1920,height=1080},2560,1440),"1080p window fits larger display");
                check(FitsDesktop(new Settings{width=3840,height=2160,mode="borderless"},2560,1440),"Borderless uses actual desktop as described");
                File.WriteAllText(temp,"{ malformed");rejected=false;try{Load(temp);}catch{rejected=true;}check(rejected && File.ReadAllText(temp)=="{ malformed","Malformed config preserved");
                using(SettingsForm form=new SettingsForm(fixture,new Settings()))check(!form.Visible&&form.ResolutionCount==5&&form.LanguageCount==1&&form.SelectedLanguage=="ja","No Mod offers Japanese only without showing a window");
                string manifestPath=ChineseManifestPath(fixture),modFolder=Path.GetDirectoryName(manifestPath);Directory.CreateDirectory(modFolder);
                byte[] header=new byte[76];Encoding.ASCII.GetBytes("TSUKIPK2").CopyTo(header,0);File.WriteAllBytes(Path.Combine(modFolder,"mod.pak"),header);
                string original="{\"format\":1,\"id\":\"tsukihime.chs231\",\"language\":\"zh-Hans\",\"enabled\":true,\"name\":\"汉化补丁\",\"version\":\"2.31-pc1\",\"baseChapterSha256\":\"preserve-test-hash\",\"extra\":{\"keep\":17}}";
                File.WriteAllText(manifestPath,original,new UTF8Encoding(false));string config=Path.Combine(fixture,"fixture-settings.json");
                check(EffectiveLanguage(fixture)==ChineseLanguage,"Installed enabled patch is authoritative over legacy Japanese preference");
                using(SettingsForm form=new SettingsForm(fixture,new Settings()))
                {
                    check(!form.Visible&&form.LanguageCount==2&&form.SelectedLanguage==ChineseLanguage,"Installed Mod offers Chinese and Japanese; selects actual enabled state");
                    form.SelectLanguage("ja");check(form.SelectedLanguage=="ja"&&File.ReadAllText(manifestPath,Encoding.UTF8)==original&&!File.Exists(config),"Changing selection or cancelling does not save");
                    form.SelectLanguage(ChineseLanguage);IntPtr formHandle=form.Handle;foreach(Control control in form.Controls){IntPtr controlHandle=control.Handle;}form.PerformLayout();using(Bitmap preview=new Bitmap(form.ClientSize.Width,form.ClientSize.Height)){form.DrawToBitmap(preview,new Rectangle(Point.Empty,preview.Size));preview.Save(Path.Combine(Path.GetDirectoryName(report),"settings-language-preview.png"));}
                    check(!form.Visible,"Settings preview did not show a window");
                }
                SaveGameSettings(fixture,config,new Settings{language="ja"});
                check(EffectiveLanguage(fixture)=="ja"&&Load(config).language=="ja","Saving Japanese disables the actual Mod");
                var savedPatch=ChinesePatch(fixture);
                check((string)savedPatch["version"]=="2.31-pc1"&&(string)savedPatch["baseChapterSha256"]=="preserve-test-hash"&&(int)((Dictionary<string,object>)savedPatch["extra"])["keep"]==17,"Language save preserves Mod version compatibility and unknown metadata");
                using(SettingsForm form=new SettingsForm(fixture,new Settings{language=ChineseLanguage}))check(form.SelectedLanguage=="ja","Reopen reflects actual disabled Mod over stale Chinese preference");
                SaveGameSettings(fixture,config,new Settings{width=3840,height=2160,mode="borderless",language=ChineseLanguage});
                var languageSaved=Load(config);check(EffectiveLanguage(fixture)==ChineseLanguage&&languageSaved.language==ChineseLanguage&&languageSaved.width==3840&&languageSaved.mode=="borderless","Saving Chinese enables actual Mod and retains display choices");
                string blocked=Path.Combine(fixture,"blocked-config");Directory.CreateDirectory(blocked);string beforeFailure=File.ReadAllText(manifestPath,Encoding.UTF8);rejected=false;
                try{SaveGameSettings(fixture,blocked,new Settings{language="ja"});}catch(IOException){rejected=true;}
                check(rejected&&File.ReadAllText(manifestPath,Encoding.UTF8)==beforeFailure,"Failed display-config save restores the prior Mod file exactly");
                File.Delete(Path.Combine(modFolder,"mod.pak"));rejected=false;try{ChinesePatch(fixture);}catch(FileNotFoundException){rejected=true;}check(rejected,"Incomplete Mod rejected before changing settings");
                File.Delete(manifestPath);rejected=false;try{SaveGameSettings(fixture,config,new Settings{language=ChineseLanguage});}catch(InvalidOperationException){rejected=true;}check(rejected,"Cannot enable Chinese when the Mod is absent");
                check(Load(config).language==ChineseLanguage,"Rejected language request preserves saved display configuration");
                string officialFolder=Path.Combine(fixture,"Mods","OfficialChinese");Directory.CreateDirectory(officialFolder);
                string officialPath=Path.Combine(officialFolder,"mod.json");
                File.WriteAllText(officialPath,original.Replace("tsukihime.chs231","tsukihime.official.zhHans"),new UTF8Encoding(false));
                File.WriteAllBytes(Path.Combine(officialFolder,"mod.pak"),header);
                check(ChineseManifestPath(fixture)==officialPath&&EffectiveLanguage(fixture)==ChineseLanguage,"Official dialogue package is recognized");
                SaveGameSettings(fixture,config,new Settings{language="ja"});
                check(EffectiveLanguage(fixture)=="ja","Japanese disables official dialogue package");
                SaveGameSettings(fixture,config,new Settings{language=ChineseLanguage});
                check(EffectiveLanguage(fixture)==ChineseLanguage&&(string)ChinesePatch(fixture)["id"]=="tsukihime.official.zhHans","Official Chinese can be re-enabled without changing package identity");
                File.WriteAllText(report,Json.Serialize(new {passed=true,count=checks.Count,checks=checks,physicalDesktop=physical,logicalDesktop=logical,unawareMetrics=unawareMetrics,awareMetrics=awareMetrics,playerStarted=false,windowShown=false,configurationTouched= temp}),Encoding.UTF8);return 0;
            }
            finally { if(File.Exists(temp))File.Delete(temp);if(Directory.Exists(fixture)){string parent=Path.GetFullPath(Path.GetDirectoryName(report)).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;if(!Path.GetFullPath(fixture).StartsWith(parent,StringComparison.OrdinalIgnoreCase))throw new IOException("Unsafe launcher fixture cleanup path");Directory.Delete(fixture,true);} }
        }
    }
    internal sealed class SettingsForm : Form
    {
        readonly string project; readonly ComboBox resolution=new ComboBox(), mode=new ComboBox(), language=new ComboBox();
        internal int ResolutionCount {get{return resolution.Items.Count;}} internal int LanguageCount {get{return language.Items.Count;}}
        internal string SelectedLanguage {get{return language.SelectedIndex==1?Program.ChineseLanguage:"ja";}}
        internal void SelectLanguage(string value){if(value==Program.ChineseLanguage&&language.Items.Count!=2)throw new InvalidOperationException("未安装汉化 Mod。");language.SelectedIndex=value==Program.ChineseLanguage?1:0;}
        internal SettingsForm(string project, Settings settings, string warning = null)
        {
            Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            this.project=project;Text=Program.ProductTitle+" · 游戏设置";ClientSize=new Size(510,290);FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=false;StartPosition=FormStartPosition.CenterScreen;AutoScaleMode=AutoScaleMode.Dpi;Font=new Font("Microsoft YaHei UI",10);
            AddLabel("分辨率",24,25);resolution.SetBounds(150,20,325,30);resolution.DropDownStyle=ComboBoxStyle.DropDownList;
            Size desktop=Program.PhysicalDesktop();
            for(int i=0;i<Program.Sizes.Length;i++){int[] s=Program.Sizes[i];resolution.Items.Add(s[0]+" × "+s[1]+(s[0]>desktop.Width||s[1]>desktop.Height?"（超过主显示器）":""));if(s[0]==settings.width&&s[1]==settings.height)resolution.SelectedIndex=i;}Controls.Add(resolution);
            AddLabel("显示模式",24,72);mode.SetBounds(150,67,325,30);mode.DropDownStyle=ComboBoxStyle.DropDownList;mode.Items.AddRange(new object[]{"窗口","无边框全屏"});mode.SelectedIndex=settings.mode=="borderless"?1:0;Controls.Add(mode);
            var patch=Program.ChinesePatch(project);
            AddLabel("游戏语言",24,119);language.SetBounds(150,114,325,30);language.DropDownStyle=ComboBoxStyle.DropDownList;language.Items.Add("日本語（日文原版）");if(patch!=null)language.Items.Add((patch["id"] as string)=="tsukihime.official.zhHans"?"简体中文（官方剧情译文）":"简体中文（v2.31 汉化 Mod）");language.SelectedIndex=patch!=null&&(bool)patch["enabled"]?1:0;Controls.Add(language);
            string languageNote=patch!=null?((patch["id"] as string)=="tsukihime.official.zhHans"?"剧情使用官方简体译文；菜单和图片文字仍为日文。":"简体中文使用已安装的 v2.31 汉化 Mod。"):"未安装 PC 汉化 Mod，仅提供日文原版。";
            Label note=AddLabel(warning!=null?warning+"\n语言与显示设置在下次启动生效。":languageNote+"\n语言与显示设置在下次启动生效，不影响存档。\n无边框全屏由显示器尺寸决定最终窗口大小。",24,162);note.Size=new Size(460,55);note.Font=new Font(Font.FontFamily,9);
            Button save=new Button{Text="保存",Bounds=new Rectangle(175,230,90,34)}, play=new Button{Text="保存并启动",Bounds=new Rectangle(275,230,120,34)}, cancel=new Button{Text="取消",Bounds=new Rectangle(405,230,75,34)};
            save.Click+=delegate{Apply(false);};play.Click+=delegate{Apply(true);};cancel.Click+=delegate{Close();};Controls.AddRange(new Control[]{save,play,cancel});AcceptButton=save;CancelButton=cancel;
        }
        Label AddLabel(string text,int x,int y){Label l=new Label{Text=text,Location=new Point(x,y),AutoSize=false,Size=new Size(120,28)};Controls.Add(l);return l;}
        void Apply(bool launch)
        {
            try{int[] s=Program.Sizes[resolution.SelectedIndex];Settings value=new Settings{width=s[0],height=s[1],mode=mode.SelectedIndex==1?"borderless":"windowed",language=SelectedLanguage};Program.SaveGameSettings(project,Program.ConfigPath(project),value);if(launch)Program.Launch(project,value);Close();}
            catch(Exception error){MessageBox.Show(this,error.Message,"无法应用设置",MessageBoxButtons.OK,MessageBoxIcon.Error);}
        }
    }
}
