// Cli.cs - the command line of UnhobbleX.exe. It sets up or removes every supported game without the panel window.
// The setup program (installer\UnhobbleX-Setup.nsi) runs it. It calls the same Installer code as the Games page, one game after another.
//   UnhobbleX.exe --list          shows each supported game and its state
//   UnhobbleX.exe --setup-all     sets up every supported game that it finds, and turns its PhysX effects on where they are off.
//                                 It never raises the shader model of a game (see Installer.ShaderModelTooLow).
//   UnhobbleX.exe --remove-all    puts the original files back in every game that is set up
// Exit code: 0 done or nothing to do, 1 a game failed, 2 the command could not start, 3 --setup-all found no supported game.
// It leaves each PhysX installer that comes with a game alone (see Installer.NoGameInstallers).
// This file keeps to C# 5, so that the older csc.exe that comes with Windows can build it.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;

namespace UnhobbleX
{
    static class Cli
    {
        public const int Done = 0, GameFailed = 1, CannotStart = 2, NoGame = 3;
        const string ListOption = "--list", SetUpOption = "--setup-all", RemoveOption = "--remove-all", HelpOption = "--help";
        const int MaxLogBytes = 256 * 1024;
        const string InstallerNote = "  The command line does not unpack the PhysX installer of this game. Set up the game in the UnhobbleX panel to use its PhysX.";
        const string ShaderNote = "  The PhysX effects of this game need a higher shader model, and old saves can then fail to load. Turn the effects on in the UnhobbleX panel.";

        // The search of the drives looks in the first two folder levels of each local drive.
        // It reads at most this many folders in one folder, and it runs for at most this many seconds.
        const int MaxSubFolders = 400, MaxSearchSeconds = 30;
        static readonly string[] SkippedFolders = { "Windows", "Users", "ProgramData", "PerfLogs", "Recovery", "Documents and Settings", "System Volume Information", "$Recycle.Bin" };

        static StreamWriter log;
        static string logPath;

        // The exe has no console of its own. This lets it print in the console of the program that started it.
        [DllImport("kernel32.dll")] static extern bool AttachConsole(int processId);

        // The option that an argument stands for, or null when the argument is not a command line option.
        static string Option(string argument)
        {
            if (argument == null) return null;
            string a = argument.ToLowerInvariant();
            if (a == ListOption || a == SetUpOption || a == RemoveOption || a == HelpOption) return a;
            return a == "-h" || a == "/?" ? HelpOption : null;
        }

        // True when the arguments ask for a command. Every other argument list starts the panel window.
        public static bool Wants(string[] args)
        {
            foreach (string a in args) if (Option(a) != null) return true;
            return false;
        }

        public static int Run(string[] args)
        {
            AttachParentConsole();
            Installer.NoGameInstallers = true;   // before the first search: Inspect reads it
            string command = null, rejected = null;
            foreach (string a in args)
            {
                string option = Option(a);
                if (option == null || (command != null && command != option)) { if (rejected == null) rejected = a; }
                else command = option;
            }
            if (rejected != null) { Say("Option not accepted: " + rejected); Say(""); ShowHelp(); return CannotStart; }
            if (command == null) { ShowHelp(); return CannotStart; }
            if (command == HelpOption) { ShowHelp(); return Done; }
            PrepareDataFolder();
            OpenLog(command);
            try
            {
                if (command == SetUpOption && Installer.OurLoader() == null)
                {
                    Say("UnhobbleX cannot find its loader file. Install UnhobbleX again. Keep the " + AppFiles.Name + " folder next to UnhobbleX.exe.");
                    return CannotStart;
                }
                List<GameInfo> games = Discover(command == SetUpOption);
                if (command == SetUpOption) return SetUpAll(games);
                if (command == RemoveOption) return RemoveAll(games);
                ListGames(games);
                return Done;
            }
            catch (Exception ex) { Say("The command stopped. " + Reason(ex)); return CannotStart; }
            finally
            {
                if (logPath != null && command != ListOption) Say("Log file: " + logPath);
                SceneLauncher.RemoveAdminCopy();
                CloseLog();
            }
        }

        static void AttachParentConsole()
        {
            if (Environment.OSVersion.Platform != PlatformID.Win32NT) return;
            try { AttachConsole(-1); } catch (Exception) { }
        }

        static void ShowHelp()
        {
            Say("UnhobbleX command line");
            Say("");
            Say("  UnhobbleX.exe --list         Show each supported game and its state.");
            Say("  UnhobbleX.exe --setup-all    Set up UnhobbleX in every supported game that it finds.");
            Say("  UnhobbleX.exe --remove-all   Put the original files back in every game.");
            Say("  UnhobbleX.exe --help         Show this text.");
            Say("");
            Say("The command looks in the Steam libraries, in the folders of other stores and in the first two folder levels of each local drive.");
            Say("Close the games before you start.");
            Say("Run the command as administrator if a game folder needs it.");
            Say("The command does not unpack the PhysX installer that comes with a game. The panel can do that.");
            Say("In a command prompt, start the program with start /wait to wait for the result.");
            Say("Exit code 0 means done. Exit code 1 means a game failed. Exit code 2 means the command did not start.");
            Say("Exit code 3 means that --setup-all found no supported game.");
        }

        // The panel asks before it keeps its data in a temporary folder. A command has nobody to ask, so it does this by itself.
        // The data folder must be chosen before DataFolder.Root is read for the first time.
        // An installed copy uses the account folder before the temporary folder, as the panel does.
        static void PrepareDataFolder()
        {
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(DataFolder.Variable)) && !DataFolder.CanWrite(Path.Combine(DataFolder.ExeFolder, DataFolder.Name))
                && !DataFolder.UseAccountFolder())
                Environment.SetEnvironmentVariable(DataFolder.Variable, Path.Combine(Path.GetTempPath(), DataFolder.Name));
            Environment.SetEnvironmentVariable(DataFolder.Variable, DataFolder.Root);
        }

        // The log goes in the data folder, or in the temp folder when the data folder cannot be written. It starts again when it is larger than 256 KB.
        // It is not in %ProgramData%\UnhobbleX: the panel only accepts that folder when it is private to administrators (see SceneLauncher).
        static void OpenLog(string command)
        {
            string[] places = { Path.Combine(DataFolder.Root, "setup.log"), Path.Combine(Path.GetTempPath(), "UnhobbleX-setup.log") };
            foreach (string path in places)
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    if (File.Exists(path) && new FileInfo(path).Length > MaxLogBytes) File.Delete(path);
                    log = new StreamWriter(path, true, new UTF8Encoding(false));
                    log.AutoFlush = true;
                    logPath = path;
                    log.WriteLine("---- " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " " + command);
                    return;
                }
                catch (Exception) { log = null; logPath = null; }
            }
        }

        static void CloseLog()
        {
            try { if (log != null) log.Dispose(); } catch (Exception) { }
            log = null;
        }

        static void Say(string line)
        {
            try { Console.Out.WriteLine(line); } catch (Exception) { }
            try { if (log != null) log.WriteLine(line); } catch (Exception) { }
        }

        // A line for the log only. The log keeps the details that the person who runs the command does not need on the screen.
        static void Note(string line)
        {
            try { if (log != null) log.WriteLine(line); } catch (Exception) { }
        }

        static void SayFolder(GameInfo g)
        {
            Say("  Folder: " + g.Dir);
        }

        static string Reason(Exception ex)
        {
            string text = ex.Message.Replace("\r", " ").Replace("\n", " ").Trim();
            if (ex is UnauthorizedAccessException && text.IndexOf("administrator", StringComparison.OrdinalIgnoreCase) < 0) text += " Run this command as administrator.";
            return text;
        }

        static string StateWord(GameInfo g)
        {
            if (g.Running) return "running";
            if (!g.CoreOk) return Installer.LeftInstaller(g) ? "needs the panel" : "unsupported build";
            if (g.State == LoaderState.Original) return "not set up";
            if (g.SetupIncomplete) return "setup incomplete";
            if (g.State == LoaderState.Outdated) return "update needed";
            return GamesView.Fixable(g) ? "set up, game effects off" : "set up";
        }

        static void ListGames(List<GameInfo> games)
        {
            foreach (GameInfo g in games)
            {
                string name = GamesView.DisplayName(g.Def);
                if (g.Dir == null) { Say(name + ": not found."); continue; }
                Say(name + ": " + StateWord(g) + ".");
                SayFolder(g);
                if (!g.CoreOk) Say("  Reason: " + GamesView.FirstSentence(g.CoreText ?? ""));
                if (Installer.LeftInstaller(g)) Say(InstallerNote);
            }
            if (games.Exists(x => x.Dir != null)) WarnAboutGpuPhysX();
        }

        // The games that the Games page finds, and the games that sit in a plain folder on a local drive, for example H:\Mafia II.
        // Only --setup-all keeps a folder that the search of the drives finds. It saves the folder in the list of Browse for Game Folder,
        // so the panel shows the game too. It does not save a game that has its own PhysX installer.
        // The other commands change nothing in that list.
        static List<GameInfo> Discover(bool keepFolders)
        {
            ReportSearch();
            List<GameInfo> games = Installer.FindGames();
            if (games.Exists(x => x.Dir == null)) FindOnDrives(games, keepFolders);
            foreach (GameInfo g in games) if (g.Dir != null) ReportGame(g);
            return games;
        }

        // Fills in the games that normal discovery did not find. The first folder that matches wins.
        // Folders at the top of a drive come before folders one level lower, so H:\Mafia II comes before H:\Backup\Mafia II.
        static void FindOnDrives(List<GameInfo> games, bool keepFolders)
        {
            Stopwatch clock = Stopwatch.StartNew();
            int looked = 0, added = 0;
            foreach (string folder in DriveFolders())
            {
                if (!games.Exists(x => x.Dir == null)) break;
                if (clock.Elapsed.TotalSeconds > MaxSearchSeconds) { Note("The search of the drives stopped after " + MaxSearchSeconds + " seconds."); break; }
                looked++;
                GameInfo found = Installer.Identify(folder);
                if (found == null) continue;
                int at = games.FindIndex(x => x.Def == found.Def);
                if (at < 0 || games[at].Dir != null) continue;
                games[at] = found;
                added++;
                Note("The search of the drives found " + GamesView.DisplayName(found.Def) + " in " + found.Dir + ".");
                // The panel lists a saved folder, and it unpacks the PhysX installer of that game. A person must pick such a folder.
                // So this command does not save it. The person adds the game with Browse for Game Folder.
                if (keepFolders && found.Def.Bundled == null) Installer.RememberFolder(found.Dir);
            }
            Note("The search of the drives ended. Folders looked at: " + looked + ". Games added to the list: " + added + ". Seconds used: " + (int)clock.Elapsed.TotalSeconds + ".");
        }

        // The folders at the top of each local drive, then the folders one level lower.
        static IEnumerable<string> DriveFolders()
        {
            var top = new List<string>();
            foreach (string root in LocalDrives()) top.AddRange(SubFolders(root));
            foreach (string folder in top) yield return folder;
            foreach (string folder in top)
                foreach (string sub in SubFolders(folder)) yield return sub;
        }

        // Fixed and removable drives only. A drive that is not ready is left out. A network drive is left out,
        // because Windows hides the network drives of a person from a program that runs as administrator.
        static List<string> LocalDrives()
        {
            var roots = new List<string>();
            try
            {
                foreach (DriveInfo d in DriveInfo.GetDrives())
                    try { if ((d.DriveType == DriveType.Fixed || d.DriveType == DriveType.Removable) && d.IsReady) roots.Add(d.RootDirectory.FullName); }
                    catch (Exception) { }
            }
            catch (Exception) { }
            return roots;
        }

        // The folders in a folder, without hidden folders, system folders, links and the folders of Windows itself.
        static List<string> SubFolders(string parent)
        {
            var list = new List<string>();
            try
            {
                foreach (DirectoryInfo d in new DirectoryInfo(parent).EnumerateDirectories())
                {
                    if (list.Count >= MaxSubFolders) break;
                    if ((d.Attributes & (FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint)) != 0) continue;
                    if (Array.Exists(SkippedFolders, s => string.Equals(s, d.Name, StringComparison.OrdinalIgnoreCase))) continue;
                    list.Add(d.FullName);
                }
            }
            catch (Exception) { }
            return list;
        }

        // The log tells a person who reads it later where the command looked, with no need to run it again.
        static void ReportSearch()
        {
            try
            {
                Note("Data folder: " + DataFolder.Root);
                Note("Administrator: " + (IsAdministrator() ? "yes" : "no"));
                var drives = new List<string>();
                foreach (DriveInfo d in DriveInfo.GetDrives())
                {
                    bool ready = false;
                    if (d.DriveType == DriveType.Fixed || d.DriveType == DriveType.Removable) try { ready = d.IsReady; } catch (Exception) { }
                    drives.Add(d.Name.TrimEnd('\\') + " " + d.DriveType.ToString().ToLowerInvariant() + (ready || d.DriveType == DriveType.Network ? "" : " not ready"));
                }
                Note("Drives: " + string.Join(", ", drives.ToArray()));
                List<string> libraries = Installer.SteamLibraries();
                Note("Steam libraries: " + (libraries.Count == 0 ? "none" : string.Join(", ", libraries.ToArray())));
                foreach (string saved in Installer.CustomFolders()) Note("Saved folder: " + saved + (Directory.Exists(saved) ? "" : " (not found)"));
                Note("Folders of other stores: " + Installer.OtherStoreFolders().Count);
            }
            catch (Exception ex) { Note("The report of the search stopped. " + Reason(ex)); }
        }

        // The folder, the size and the SHA-256 of the game's exe. They show which build of the game it is.
        static void ReportGame(GameInfo g)
        {
            string name = GamesView.DisplayName(g.Def);
            Note(name + " folder: " + g.Dir);
            try
            {
                string exe = Path.Combine(g.Dir, g.Def.Exe);
                using (SHA256 sha = SHA256.Create())
                using (FileStream stream = File.OpenRead(exe))
                    Note(name + " exe: " + new FileInfo(exe).Length + " bytes, SHA-256 " + BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", ""));
            }
            catch (Exception ex) { Note(name + " exe: not read. " + Reason(ex)); }
        }

        static bool IsAdministrator()
        {
            try { return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator); }
            catch (Exception) { return false; }
        }

        // UnhobbleX speeds up PhysX on the CPU. When the NVIDIA Control Panel sends PhysX to the graphics card, the games use the card
        // and UnhobbleX has no effect. The Games page of the panel shows the same notice.
        static void WarnAboutGpuPhysX()
        {
            try
            {
                if (!Installer.HasNvidiaGpu() || Installer.PhysXOnGpu() != true) return;
                Say("PhysX processor: GPU (NVIDIA Control Panel). UnhobbleX has no effect on GPU PhysX.");
                Say("Set the PhysX processor to CPU in the NVIDIA Control Panel, then start the game again.");
            }
            catch (Exception) { }
        }

        // It does the same steps as "Set up all" on the Games page. It sets up or updates the loader,
        // then it turns PhysX effects on where they are off.
        // A game that is running or has an unsupported PhysX build is not changed. One failed game does not stop the others.
        static int SetUpAll(List<GameInfo> games)
        {
            int found = 0, setUp = 0, already = 0, skipped = 0, failed = 0;
            foreach (GameInfo g in games)
            {
                if (g.Dir == null) continue;
                found++;
                string name = GamesView.DisplayName(g.Def);
                if (g.Running) { Say(name + ": failed. The game is running. Close the game first."); SayFolder(g); failed++; continue; }
                if (!g.CoreOk)
                {
                    Say(name + ": skipped. " + GamesView.FirstSentence(g.CoreText ?? ""));
                    SayFolder(g);
                    if (Installer.LeftInstaller(g)) Say(InstallerNote);
                    skipped++;
                    continue;
                }
                // A shader model change can stop old saves from loading. Only the panel makes that change, after its warning.
                bool shader = Installer.ShaderModelTooLow(g);
                bool install = g.State != LoaderState.Current, effects = GamesView.Fixable(g) && !shader;
                if (!install && !effects)
                {
                    Say(name + ": already set up.");
                    SayFolder(g);
                    if (shader) Say(ShaderNote);
                    if (Installer.LeftInstaller(g)) Say(InstallerNote);
                    already++;
                    continue;
                }
                try
                {
                    if (install) GamesView.InstallOne(g);
                    if (effects) Installer.TurnOnPhysXEffects(g);
                    Say(name + ": set up.");
                    SayFolder(g);
                    if (shader) Say(ShaderNote);
                    if (Installer.LeftInstaller(g)) Say(InstallerNote);
                    setUp++;
                }
                catch (Exception ex) { Say(name + ": failed. " + Reason(ex)); SayFolder(g); failed++; }
            }
            if (found == 0)
            {
                Say("No supported game was found.");
                Say("UnhobbleX looked in the Steam libraries, in the folders of other stores and in the first two folder levels of each local drive.");
                Say("To add a game from another place, open the UnhobbleX panel and use Browse for Game Folder.");
                return NoGame;
            }
            Say("Result: " + setUp + " set up, " + already + " already set up, " + skipped + " skipped, " + failed + " failed.");
            if (failed > 0) Say("Fix the reasons above, then run this command again.");
            WarnAboutGpuPhysX();
            return failed > 0 ? GameFailed : Done;
        }

        // The same steps as "Remove all" on the Games page. A game with no kept copy of its original loader stays as it is:
        // removing it anyway leaves the game without a PhysXLoader.dll, and only the person who owns the game can decide that.
        static int RemoveAll(List<GameInfo> games)
        {
            int removed = 0, notSetUp = 0, failed = 0;
            foreach (GameInfo g in games)
            {
                if (g.Dir == null) continue;
                string name = GamesView.DisplayName(g.Def);
                if (g.State == LoaderState.Original) { Say(name + ": not set up."); SayFolder(g); notSetUp++; continue; }
                if (g.Running) { Say(name + ": failed. The game is running. Close the game first."); SayFolder(g); failed++; continue; }
                try
                {
                    GamesView.RemoveOne(g);
                    Say(name + ": removed. The original files are back.");
                    SayFolder(g);
                    removed++;
                }
                catch (NoBackupException)
                {
                    Say(name + ": failed. No copy of the original PhysXLoader.dll is kept, so UnhobbleX is still in this game. Remove it in the UnhobbleX panel, or let Steam verify the game files.");
                    SayFolder(g);
                    failed++;
                }
                catch (Exception ex) { Say(name + ": failed. " + Reason(ex)); SayFolder(g); failed++; }
            }
            Say("Result: " + removed + " removed, " + notSetUp + " not set up, " + failed + " failed.");
            if (failed > 0) Say("Fix the reasons above, then run this command again.");
            return failed > 0 ? GameFailed : Done;
        }
    }
}
