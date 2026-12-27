using System;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace UnhobbleX
{
    // Everything UnhobbleX keeps for itself (panel settings, keyboard shortcuts, benchmark runs, test-scene backups) lives in
    // one folder next to UnhobbleX.exe, so deleting the UnhobbleX folder removes it all. Game folders are the exception: setup changes them,
    // and Remove on the Games page puts them back.
    // UNHOBBLEX_DATA overrides the location (development, tests). The panel publishes the folder it uses in that variable, so the scene and
    // benchmark scripts it starts write to the same place.
    static class DataFolder
    {
        internal const string Name = "UnhobbleX-data", Variable = "UNHOBBLEX_DATA";
        static string root;

        internal static string ExeFolder { get { return Path.GetDirectoryName(Path.GetFullPath(Assembly.GetExecutingAssembly().Location)); } }
        static string Override { get { string v = Environment.GetEnvironmentVariable(Variable); return !string.IsNullOrEmpty(v) && Path.IsPathRooted(v) ? Path.GetFullPath(v) : null; } }
        internal static string Root { get { return root ?? (root = Override ?? Path.Combine(ExeFolder, Name)); } }
        internal static string In(params string[] parts) { return Path.Combine(Root, Path.Combine(parts)); }
        // UNHOBBLEX_GAMES_READ_ONLY=1 (tests, tools/test_gate.py): the panel copies nothing into game folders by itself. A test panel with a scratch
        // data folder would otherwise give the real set-up games its scratch keys and own-effects switch, or delete theirs.
        internal static bool GamesReadOnly { get { return Environment.GetEnvironmentVariable("UNHOBBLEX_GAMES_READ_ONLY") == "1"; } }

        // Run from inside a ZIP, Windows and archivers unpack the exe into the temp folder, and everything saved there is lost later.
        internal static bool InTemp(string folder)
        {
            try { return Inside(folder, Path.GetTempPath()); } catch (Exception) { return false; }
        }
        static bool Inside(string folder, string parent)
        {
            try {
                if (string.IsNullOrEmpty(parent)) return false;
                string top = Path.GetFullPath(parent).TrimEnd('\\') + "\\";
                return (Path.GetFullPath(folder).TrimEnd('\\') + "\\").StartsWith(top, StringComparison.OrdinalIgnoreCase);
            } catch (Exception) { return false; }
        }
        static bool InProgramFiles(string folder)
        {
            return Inside(folder, Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles))
                || Inside(folder, Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86));
        }

        // Under Program Files, an account without administrator rights cannot write next to the exe. It saves in
        // %LOCALAPPDATA%\UnhobbleX instead. The test scripts also use that folder when they run alone.
        static string AccountFolder
        {
            get {
                string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                return local.Length == 0 ? null : Path.Combine(local, "UnhobbleX");
            }
        }
        // True when an installed copy uses the account folder. Then the list of game folders next to the exe counts too.
        internal static bool InAccount { get { return InProgramFiles(ExeFolder) && string.Equals(Root, AccountFolder, StringComparison.OrdinalIgnoreCase); } }

        // Selects the account folder for a copy under Program Files that cannot save next to the exe. False in each other case.
        // A process that can write next to the exe keeps that folder and does not read the account folder.
        internal static bool UseAccountFolder()
        {
            string mine = AccountFolder;
            if (Override != null || mine == null || !InProgramFiles(ExeFolder) || CanWrite(Path.Combine(ExeFolder, Name)) || !CanWrite(mine)) return false;
            root = mine;
            return true;
        }
        internal static bool CanWrite(string folder)
        {
            try {
                Directory.CreateDirectory(folder);
                string probe = Path.Combine(folder, ".unhobblex-write-test-" + Guid.NewGuid().ToString("N"));
                using (new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose)) { }
                return true;
            } catch (Exception) { return false; }
        }

        // Called once when the panel starts (not for --demo previews). False: the user chose not to continue.
        internal static bool CheckAtStartup()
        {
            if (Override == null) {
                string exe = ExeFolder, problem = null; bool writable = CanWrite(Root);
                // An installed copy saves in the account folder, with no warning.
                if (!writable && AppFiles.Root != null && !InTemp(exe)) writable = UseAccountFolder();
                if (InTemp(exe))
                    problem = "UnhobbleX is running from a temporary folder, probably straight from inside the ZIP file.\n\n"
                        + "Extract the ZIP to a folder of your own first (right-click it > Extract All), then run UnhobbleX.exe from there. "
                        + "UnhobbleX needs the \"" + AppFiles.Name + "\" folder that comes with it, and keeps its settings and benchmark runs in the \"" + Name + "\" folder next to the exe. Anything kept in a temporary folder is lost later.";
                else if (AppFiles.Root == null)
                    problem = "The \"" + AppFiles.Name + "\" folder is missing next to UnhobbleX.exe:\n" + exe + "\n\n"
                        + "It holds the PhysX loader, the test scenes and the mini-game. Extract the whole ZIP again, keeping UnhobbleX.exe and the "
                        + AppFiles.Name + " folder together. Without it the panel can't set up games.";
                else if (!writable)
                    problem = "UnhobbleX can't save in its own folder:\n" + exe + "\n\n"
                        + "It keeps its settings and benchmark runs in an \"" + Name + "\" folder next to the exe. "
                        + "Move the UnhobbleX folder somewhere you can write to, such as Documents or your games folder, and run it from there.";
                if (problem != null) {
                    if (MessageBox.Show(problem + "\n\nContinue anyway?", "UnhobbleX", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return false;
                    if (!writable) root = Path.Combine(Path.GetTempPath(), Name);       // this session only; Windows clears it eventually
                }
            }
            Environment.SetEnvironmentVariable(Variable, Root);
            return true;
        }
    }

    // The files that come with UnhobbleX.exe: the PhysX loader, the test-scene scripts and the mini-game. The release ZIP ships them as
    // plain files in an UnhobbleX-files folder next to the exe, in the source tree's own layout (loader\, scripts\, tools\, playground\,
    // assets\), so a source checkout works the same way: a panel built in the repo (tools\UnhobbleX or dist) finds the repo root above it.
    // The panel never writes programs or scripts out of itself; it runs these files where they are (an elevated panel copies the scene
    // scripts to an administrators-only folder first, see SceneLauncher).
    static class AppFiles
    {
        internal const string Name = "UnhobbleX-files";
        static readonly object gate = new object();
        static string root; static bool searched;

        static bool Holds(string folder) { return File.Exists(Path.Combine(folder, @"scripts\FixPhysx_SceneLauncher.ps1")) && File.Exists(Path.Combine(folder, "SceneCatalog.json")); }
        // Null when neither the shipped folder nor a source checkout is found.
        internal static string Root {
            get {
                lock (gate) {
                    if (searched) return root;
                    searched = true;
                    try {
                        string here = DataFolder.ExeFolder, shipped = Path.Combine(here, Name);
                        if (Holds(shipped)) return root = shipped;
                        // tools\UnhobbleX\UnhobbleX.exe and dist\UnhobbleX.exe in a source checkout: the repo is at most two folders up.
                        string up = here;
                        for (int i = 0; i < 2 && up != null; i++) { up = Path.GetDirectoryName(up); if (up != null && File.Exists(Path.Combine(up, @"tools\UnhobbleX\build.bat")) && Holds(up)) return root = up; }
                    } catch (Exception) { }
                    return root = null;
                }
            }
        }
        // The full path of a file that comes with UnhobbleX, or an error the player can act on.
        internal static string Need(string relative)
        {
            string folder = Root;
            if (folder == null) throw new FileNotFoundException("The " + Name + " folder is missing next to UnhobbleX.exe. Extract the whole UnhobbleX ZIP again, keeping UnhobbleX.exe and the " + Name + " folder together.");
            string path = Path.Combine(folder, relative);
            if (!File.Exists(path)) throw new FileNotFoundException("A file that comes with UnhobbleX is missing: " + Name + "\\" + relative + ". Extract the whole UnhobbleX ZIP again.", path);
            return path;
        }
    }
}
