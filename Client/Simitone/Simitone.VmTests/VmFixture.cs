using System;
using System.IO;
using System.Linq;
using FSO.Common;
using FSO.Content;
using FSO.SimAntics;
using FSO.SimAntics.NetPlay.Drivers;
using FSO.SimAntics.NetPlay.Model;
using FSO.SimAntics.NetPlay.Model.Commands;
using FSO.SimAntics.Engine.TSOTransaction;
using FSO.SimAntics.Model;
using Xunit;

namespace Simitone.VmTests
{
    /// <summary>
    /// Loads TS1 content once per test run with no graphics device (ContentMode.SERVER).
    /// Needs: SIMS_PATH (The Sims install, or the default Maxis path) and a built game for the Content folder
    /// (SIMITONE_OUT or out/game from Tools/build.ps1). Otherwise every vm test is SKIPPED with the reason.
    /// User data goes to a fresh temp folder, so the tests start from pristine neighbourhood files and never touch saves.
    /// </summary>
    public class VmFixture : IDisposable
    {
        public string SkipReason { get; }
        public string UserDir { get; }

        static string RepoRoot()
        {
            var d = new DirectoryInfo(AppContext.BaseDirectory);
            while (d != null && !File.Exists(Path.Combine(d.FullName, ".gitmodules"))) d = d.Parent;
            return d?.FullName;
        }

        public VmFixture()
        {
            var sims = Environment.GetEnvironmentVariable("SIMS_PATH");
            if (string.IsNullOrEmpty(sims)) sims = @"C:\Program Files (x86)\Maxis\The Sims";
            if (!File.Exists(Path.Combine(sims, "UserData", "Neighborhood.iff")))
            { SkipReason = $"no Sims install at '{sims}' (set SIMS_PATH)"; return; }

            var game = Environment.GetEnvironmentVariable("SIMITONE_OUT");
            if (string.IsNullOrEmpty(game) && RepoRoot() is string r) game = Path.Combine(r, "out", "game");
            if (game == null || !Directory.Exists(Path.Combine(game, "Content", "TS1Patch")))
            { SkipReason = $"no built game at '{game}' (run pwsh Tools/build.ps1)"; return; }

            // content paths are relative ("Content/...") throughout the engine
            Directory.SetCurrentDirectory(game);
            UserDir = Path.Combine(Path.GetTempPath(), "simitone-vmtests-" + Guid.NewGuid().ToString("N")) + "/";
            Directory.CreateDirectory(UserDir);

            // SIMITONE_VM_USERDATA: start from this UserData folder (e.g. a played save) instead of the install's pristine one
            var seed = Environment.GetEnvironmentVariable("SIMITONE_VM_USERDATA");
            if (!string.IsNullOrEmpty(seed)) CopyDir(seed, Path.Combine(UserDir, "UserData"));

            FSOEnvironment.ContentDir = "Content/";
            FSOEnvironment.UserDir = UserDir.Replace(Path.DirectorySeparatorChar, '/');
            FSOEnvironment.Enable3D = false;
            Content.Target = FSOEngineMode.TS1;
            ModObjectFiles.Write(Path.Combine(UserDir, "Objects"));
            // SIMITONE_EXTRA_OBJECTS: also load the .iff files of this folder as mod objects (to try real object files)
            if (Environment.GetEnvironmentVariable("SIMITONE_EXTRA_OBJECTS") is string extra && Directory.Exists(extra))
                foreach (var f in Directory.GetFiles(extra, "*.iff")) File.Copy(f, Path.Combine(UserDir, "Objects", Path.GetFileName(f)), true);
            Content.ModObjectsDir = Path.Combine(UserDir, "Objects").Replace(Path.DirectorySeparatorChar, '/') + "/";
            Content.TS1HybridBasePath = sims.Replace(Path.DirectorySeparatorChar, '/').TrimEnd('/') + "/";
            // same order as Simitone's LoadingScreen: VM config (binds the BHAV assembler) before content
            VMContext.InitVMConfig(true);
            VM.UseWorld = false; // no LotView world/blueprint, as on the FreeSO lot server
            Content.Init(Content.TS1HybridBasePath, ContentMode.SERVER);
        }

        /// <summary>A fresh headless VM with house <paramref name="house"/> loaded and its family made active.</summary>
        public VM LoadHouse(short house)
        {
            var neigh = Content.Get().Neighborhood;
            var family = neigh.GetFamilyForHouse(house);
            var driver = new VMServerDriver(new VMTS1GlobalLinkStub());
            var vm = new VM(new VMContext(null), driver, new VMNullHeadlineProvider());
            vm.Init();
            if (family != null)
            {
                family.SelectWholeFamily();
                vm.TS1State.ActivateFamily(vm, family);
            }
            var path = neigh.GetHousePath(house);
            vm.SendCommand(new VMBlueprintRestoreCmd
            {
                JobLevel = short.Parse(path.Substring(path.Length - 6, 2)),
                XMLData = File.ReadAllBytes(path),
                IffData = true,
            });
            vm.SpeedMultiplier = -1;
            vm.Tick();
            vm.SpeedMultiplier = 1;
            vm.SetGlobalValue(32, (short)(family == null ? 1 : 0));

            // the local player joins, as in TS1GameScreen.InitializeLot: makes a family Sim the controlled one.
            // Without it every Sim is a Visitor and walks off the lot within ~1000 ticks.
            vm.MyUID = FSO.SimAntics.Utils.VMTS1ActivatorNew.LocalPlayerPersistID;
            driver.ConnectClient(new VMNetClient
            {
                PersistID = FSO.SimAntics.Utils.VMTS1ActivatorNew.LocalPlayerPersistID,
                RemoteIP = "local",
                AvatarState = new VMNetAvatarPersistState
                {
                    Name = "test",
                    DefaultSuits = new VMAvatarDefaultSuits(false),
                    PersistID = FSO.SimAntics.Utils.VMTS1ActivatorNew.LocalPlayerPersistID,
                    Permissions = FSO.SimAntics.Model.TSOPlatform.VMTSOAvatarPermissions.Admin,
                    Budget = 1000000,
                },
            });
            vm.Tick();
            return vm;
        }

        static void CopyDir(string from, string to)
        {
            foreach (var d in Directory.EnumerateDirectories(from, "*", SearchOption.AllDirectories))
                Directory.CreateDirectory(Path.Combine(to, Path.GetRelativePath(from, d)));
            Directory.CreateDirectory(to);
            foreach (var f in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
                File.Copy(f, Path.Combine(to, Path.GetRelativePath(from, f)));
        }

        public void Dispose()
        {
            if (UserDir == null || !Directory.Exists(UserDir)) return;
            // files copied from Program Files keep their read-only flag
            foreach (var f in Directory.EnumerateFiles(UserDir, "*", SearchOption.AllDirectories))
                File.SetAttributes(f, FileAttributes.Normal);
            try { Directory.Delete(UserDir, true); }
            catch (IOException) { /* content can still hold a handle; the folder is in %TEMP% */ }
        }
    }

    [CollectionDefinition("vm")]
    public class VmCollection : ICollectionFixture<VmFixture> { }
}
