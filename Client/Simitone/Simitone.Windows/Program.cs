using FSO.Client;
using FSO.Common;
using FSO.LotView;
using Simitone.Client;
using Simitone.Windows.GameLocator;
using Simitone.Windows.Utils;
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace Simitone.Windows
{
#if WINDOWS || LINUX
    /// <summary>
    /// The main class.
    /// </summary>
    public static class Program
    {
        /// <summary>
        /// The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main(string[] args)
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            Directory.SetCurrentDirectory(baseDir);
            AppDomain.CurrentDomain.AssemblyResolve += OnAssemblyResolve;

            OperatingSystem os = Environment.OSVersion;
            PlatformID pid = os.Platform;

            ILocator gameLocator;
            bool linux = pid == PlatformID.MacOSX || pid == PlatformID.Unix;
            if (linux && Directory.Exists("/Users"))
                gameLocator = new MacOSLocator();
            else if (linux)
                gameLocator = new LinuxLocator();
            else
                gameLocator = new WindowsLocator();

            var useDX = !linux;
            var path = gameLocator.FindTheSims1();


            FSOEnvironment.Enable3D = false;
            bool ide = false;
            bool aa = false;
            bool jit = false;
            bool testHook = false;
            bool testFault = false, testProbe = false, testPage = false;
            string testWeather = null;
            bool foreground = false, background = false;
            #region User resolution parmeters

            FSOEnvironment.Args = string.Join(" ", args);

            foreach (var arg in args)
            {
                if (arg[0] == '-')
                {
                    var cmd = arg.Substring(1);
                    if (cmd.StartsWith("lang"))
                    {
                        GlobalSettings.Default.LanguageCode = byte.Parse(cmd.Substring(4));
                    }
                    else if (cmd.StartsWith("weather")) testWeather = cmd.Substring(7); // with -testhook: this weather, e.g. -weatherrain (default clear, so the e2e runs do not depend on the forecast)
                    else if (cmd.StartsWith("hz")) GlobalSettings.Default.TargetRefreshRate = int.Parse(cmd.Substring(2));
                    else
                    {
                        //normal style param
                        switch (cmd)
                        {
                            case "ide":
                                ide = true;
                                break;
                            case "3d":
                                FSOEnvironment.Enable3D = true;
                                break;
                            case "aa":
                                aa = true;
                                break;
                            case "jit":
                                jit = true;
                                break;
                            case "dx":
                            case "dx11":
                                useDX = true;
                                break;
                            case "gl":
                            case "ogl":
                                useDX = false;
                                break;
                            case "touch":
                                FSOEnvironment.SoftwareKeyboard = true;
                                break;
                            case "nosound":
                                FSOEnvironment.NoSound = true;
                                break;
                            case "testhook":
                                testHook = true;
                                break;
                            case "testfault": // with -testhook: add a module that fails, to check fault isolation
                                testFault = true;
                                break;
                            case "testprobe": // with -testhook: add a module that logs the interface events
                                testProbe = true;
                                break;
                            case "testpage": // with -testhook: the Options button opens a bare test page
                                testPage = true;
                                break;
                            case "background": // open behind other windows, muted (implied by -testhook)
                                background = true;
                                break;
                            case "foreground": // with -testhook: show the window as usual
                                foreground = true;
                                break;
                            case string s when s.StartsWith("path"): //The Sims path
                                path = s.Length > 4 ? s.Substring(4).Trim('"').Replace('\\', '/') + "/" : path;
                                break;
                        }
                    }
                }
            }
            #endregion
            useDX = MonogameLinker.Link(useDX);
            BackgroundWindow.Enabled = (testHook || background) && !foreground;
            if (testHook) StartTestHook(); // after Link: the input types load MonoGame

            FSO.Files.ImageLoaderHelpers.BitmapFunction = BitmapReader;
            AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;

            FSOEnvironment.SoftwareDepth = false;
            FSOEnvironment.UseMRT = true;

            if (path != null)
            {
                FSOEnvironment.ContentDir = "Content/";
                FSOEnvironment.GFXContentDir = "Content/" + (useDX ? "DX/" : "OGL/");
                FSOEnvironment.UserDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Simitone/").Replace('\\', '/');
                Directory.CreateDirectory(FSOEnvironment.UserDir);
                // .iff objects dropped in Documents/Simitone/Objects are loaded like the game's own Downloads
                Directory.CreateDirectory(Path.Combine(FSOEnvironment.UserDir, "Objects"));
                FSO.Content.Content.ModObjectsDir = Path.Combine(FSOEnvironment.UserDir, "Objects/").Replace('\\', '/');
                // the SimReMods Seasons objects only start when the game edition global says the expansion is there (flag 9 = 0x100); its Global.iff in Overrides marks it
                if (File.Exists(Path.Combine(FSOEnvironment.UserDir, "Overrides/Global.iff"))) FSO.SimAntics.VM.ExtraGameEdition = 0x100;
                StartMods(testHook && testFault, testHook && testProbe, testHook && testPage, testHook ? (testWeather ?? "clear") : null);
                FSOEnvironment.Linux = false;
                FSOEnvironment.DirectX = useDX;
                FSOEnvironment.GameThread = Thread.CurrentThread;
                if (GlobalSettings.Default.LanguageCode == 0) GlobalSettings.Default.LanguageCode = 1;
                FSO.Files.Formats.IFF.Chunks.STR.DefaultLangCode = (FSO.Files.Formats.IFF.Chunks.STRLangCode)GlobalSettings.Default.LanguageCode;

                GlobalSettings.Default.StartupPath = path;
                GlobalSettings.Default.TS1HybridEnable = true;
                GlobalSettings.Default.TS1HybridPath = path;
                GlobalSettings.Default.ClientVersion = "0";
                GlobalSettings.Default.LightingMode = 3;
                GlobalSettings.Default.AntiAlias = aa ? 1 : 0;
                GlobalSettings.Default.ComplexShaders = true;
                GlobalSettings.Default.EnableTransitions = true;

                if (ide) new FSO.IDE.VolcanicStartProxy().InitVolcanic(args);

                var assemblies = new FSO.SimAntics.JIT.Runtime.AssemblyStore();
                //var globals = new TS1.Scripts.Dummy(); //make sure scripts assembly is loaded
                if (jit) assemblies.InitAOT();
                FSO.SimAntics.Engine.VMTranslator.INSTANCE = new FSO.SimAntics.JIT.Runtime.VMAOTTranslator(assemblies);

                var start = new GameStartProxy();
                start.Start(useDX);
            }
        }

        /// <summary>
        /// Starts the feature modules. Own method for the same reason as StartTestHook: modules reference game types.
        /// </summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void StartMods(bool testFault, bool testProbe, bool testPage, string testWeather)
        {
            var config = Simitone.Mods.ModsConfig.Load(Path.Combine(FSOEnvironment.UserDir, "mods.ini"));
            var log = new Simitone.Mods.ModLog(Path.Combine(FSOEnvironment.UserDir, "mods.log"));
            var host = new Simitone.Mods.ModHost(config, log.Write, Simitone.Mods.FaultNotice.Show, new Simitone.Mods.LotState());
            if (testFault) host.Register(new Simitone.Mods.TestFaultModule());
            if (testProbe) host.Register(new Simitone.Mods.TestProbeModule());
            if (testPage) host.Register(new Simitone.Mods.TestPageModule());
            // feature modules, in the order they run (after the test ones, which watch requests without taking them)
            var settings = new Simitone.Mods.ModSettings(FSOEnvironment.UserDir);
            // before the pie: it notes what the player pointed at and leaves the menu to the next one
            var conversations = new Simitone.Mods.Conversations.ConversationsModule(FSOEnvironment.UserDir, server: new Simitone.Mods.Conversations.LayaServer(), settings: settings);
            host.Register(conversations);
            host.Register(new Simitone.Mods.Pie.PieModule(settings));
            var switchOff = new Simitone.Mods.Devices.SwitchOffModule(settings);
            host.Register(switchOff);
            var seasons = new Simitone.Mods.Seasons.SeasonsModule(settings, FSOEnvironment.UserDir);
            host.Register(seasons);
            var weather = new Simitone.Mods.Sky.WeatherModule(settings, seasons);
            if (testWeather != null) weather.Force = System.Enum.Parse<Simitone.Mods.Seasons.Weather>(testWeather, true);
            host.Register(weather);
            host.Register(new Simitone.Mods.Sky.WeatherSound(settings, weather));
            host.Register(new Simitone.Mods.Sky.ExposureModule(settings, weather, seasons));
            // an object made with the object kit: written into the mod objects folder before the content loads
            Simitone.Mods.Seasons.WeatherStation.Install(Path.Combine(FSOEnvironment.UserDir, "Objects"));
            host.Register(new Simitone.Mods.Seasons.WeatherStation(seasons));
            Simitone.Mods.Seasons.Snowman.Install(Path.Combine(FSOEnvironment.UserDir, "Objects"));
            host.Register(new Simitone.Mods.Seasons.Snowman(weather));
            Simitone.Mods.Seasons.WeatherStone.Install(Path.Combine(FSOEnvironment.UserDir, "Objects"));
            host.Register(new Simitone.Mods.Seasons.WeatherStone(weather));
            host.Register(new Simitone.Mods.Pages.OptionsModule(settings, conversations, switchOff, seasons));
            host.Start();
        }

        /// <summary>
        /// Synthetic input + game control over the "simitone-test" pipe (simtool). Only with -testhook; no pipe otherwise.
        /// Separate method so Main's JIT does not resolve MonoGame before MonogameLinker has set up where it loads from.
        /// </summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void StartTestHook()
        {
            var testInput = new FSO.Common.Input.PipeInputSource();
            testInput.AddCommands(GameControl.Verbs, GameControl.Run, GameControl.Drain);
            FSO.Common.Input.InputSource.Current = testInput;
            testInput.HasFocus = BackgroundWindow.IsForeground;
            testInput.Start();
        }

        private static System.Reflection.Assembly OnAssemblyResolve(object sender, ResolveEventArgs args)
        {
            try
            {
                var name = args.Name;
                if (name.StartsWith("FSO.Scripts"))
                {
                    return AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(x => x.FullName == name);
                }
                else
                {
                    var assemblyPath = Path.Combine(MonogameLinker.AssemblyDir, args.Name.Substring(0, name.IndexOf(',')) + ".dll");
                    var assembly = Assembly.LoadFrom(assemblyPath);
                    return assembly;
                }
            }
            catch (Exception e)
            {
                return null;
            }
        }

        private static void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            var exception = e.ExceptionObject;
            if (exception is OutOfMemoryException)
            {
                MessageBox.Show(e.ExceptionObject.ToString(), "Out of Memory! FreeSO needs to close.");
            }
            else
            {
                MessageBox.Show(e.ExceptionObject.ToString(), "A fatal error occured! Screenshot this dialog and post it on Discord.");
            }
        }

        public static Tuple<byte[], int, int> BitmapReader(Stream str)
        {
            Bitmap image = (Bitmap)Bitmap.FromStream(str);
            try
            {
                // Fix up the Image to match the expected format
                image = (Bitmap)image.RGBToBGR();

                var data = new byte[image.Width * image.Height * 4];

                BitmapData bitmapData = image.LockBits(new System.Drawing.Rectangle(0, 0, image.Width, image.Height),
                    ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                if (bitmapData.Stride != image.Width * 4)
                    throw new NotImplementedException();
                Marshal.Copy(bitmapData.Scan0, data, 0, data.Length);
                image.UnlockBits(bitmapData);

                return new Tuple<byte[], int, int>(data, image.Width, image.Height);
            }
            finally
            {
                image.Dispose();
            }
        }

        // RGB to BGR convert Matrix
        private static float[][] rgbtobgr = new float[][]
          {
             new float[] {0, 0, 1, 0, 0},
             new float[] {0, 1, 0, 0, 0},
             new float[] {1, 0, 0, 0, 0},
             new float[] {0, 0, 0, 1, 0},
             new float[] {0, 0, 0, 0, 1}
          };


        internal static Image RGBToBGR(this Image bmp)
        {
            Image newBmp;
            if ((bmp.PixelFormat & System.Drawing.Imaging.PixelFormat.Indexed) != 0)
            {
                newBmp = new Bitmap(bmp.Width, bmp.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            }
            else
            {
                // Need to clone so the call to Clear() below doesn't clear the source before trying to draw it to the target.
                newBmp = (Image)bmp.Clone();
            }

            try
            {
                System.Drawing.Imaging.ImageAttributes ia = new System.Drawing.Imaging.ImageAttributes();
                System.Drawing.Imaging.ColorMatrix cm = new System.Drawing.Imaging.ColorMatrix(rgbtobgr);

                ia.SetColorMatrix(cm);
                using (System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(newBmp))
                {
                    g.Clear(Color.Transparent);
                    g.DrawImage(bmp, new System.Drawing.Rectangle(0, 0, bmp.Width, bmp.Height), 0, 0, bmp.Width, bmp.Height, System.Drawing.GraphicsUnit.Pixel, ia);
                }
            }
            finally
            {
                if (newBmp != bmp)
                {
                    bmp.Dispose();
                }
            }

            return newBmp;
        }
    }
#endif
}
