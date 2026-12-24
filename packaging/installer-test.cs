// A test helper for packaging/test-linux.sh. It is not a part of UnhobbleX.
//   make <msi> <cab>            Writes a test installer with the files of the cabinet.
//   setup <exe> <game folder>   Calls the setup method of the Games page of UnhobbleX.
//   link <folder>               Gives exit code 0 when Windows shows the folder as a link.
//   unpack <exe> <msi> <folder> Unpacks a real installer of Mafia II into the folder and checks its core. It changes no game.
using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

static class InstallerTest
{
    static int Main(string[] args)
    {
        try
        {
            if (args.Length == 3 && args[0] == "make") { Make(args[1], args[2]); return 0; }
            if (args.Length == 3 && args[0] == "setup") { Setup(args[1], args[2]); return 0; }
            if (args.Length == 4 && args[0] == "unpack") return Unpack(args[1], args[2], Path.GetFullPath(args[3]));
            if (args.Length == 2 && args[0] == "link") return (File.GetAttributes(args[1]) & FileAttributes.ReparsePoint) != 0 ? 0 : 3;
            Console.WriteLine("Unknown command.");
        }
        catch (Exception ex) { Console.WriteLine((ex is TargetInvocationException ? ex.InnerException : ex).Message); }
        return 1;
    }

    static int Unpack(string exe, string msi, string folder)
    {
        if (!File.Exists(msi)) { Console.WriteLine("No installer file at \"" + msi + "\"."); return 2; }
        msi = Path.GetFullPath(msi);
        Console.WriteLine("Installer: " + msi + "  " + new FileInfo(msi).Length + " bytes");
        Assembly program = Assembly.LoadFrom(exe);
        BindingFlags any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
        Directory.CreateDirectory(folder);
        program.GetType("UnhobbleX.InstallerFiles", true).GetMethod("Unpack", any).Invoke(null, new object[] { msi, folder });
        MethodInfo crc = program.GetType("UnhobbleX.Installer", true).GetMethod("Crc32", any);
        int result = 1;
        foreach (string file in Directory.GetFiles(folder, "*.dll", SearchOption.AllDirectories))
        {
            long size = new FileInfo(file).Length;
            uint sum = (uint)crc.Invoke(null, new object[] { file });
            Console.WriteLine(file.Substring(folder.Length + 1) + "  " + size + " bytes  CRC32 " + sum.ToString("X8"));
            if (size == 3032416 && sum == 0xB25965F1 && Path.GetFileName(Path.GetDirectoryName(file)) == "v2.8.3") result = 0;
        }
        Console.WriteLine(result == 0 ? "OK: this is the PhysX core that UnhobbleX expects for Mafia II." : "FAIL: the expected PhysX core of Mafia II is not there.");
        return result;
    }

    static void Setup(string exe, string folder)
    {
        Type installer = Assembly.LoadFrom(exe).GetType("UnhobbleX.Installer", true);
        BindingFlags any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
        object game = installer.GetMethod("Identify", any).Invoke(null, new object[] { folder });
        if (game == null) throw new InvalidOperationException("UnhobbleX does not see a game in " + folder);
        installer.GetMethod("Install", any).Invoke(null, new[] { game });
    }

    // The tables that UnhobbleX reads. The sizes must agree with the files that test-linux.sh puts in the cabinet.
    static void Make(string msi, string cab)
    {
        uint db;
        Check(MsiOpenDatabaseW(msi, new IntPtr(3), out db));   // 3 makes a new database
        Run(db, "CREATE TABLE `Directory` (`Directory` CHAR(72) NOT NULL, `Directory_Parent` CHAR(72), `DefaultDir` CHAR(255) NOT NULL PRIMARY KEY `Directory`)");
        Run(db, "CREATE TABLE `Component` (`Component` CHAR(72) NOT NULL, `Directory_` CHAR(72) NOT NULL PRIMARY KEY `Component`)");
        Run(db, "CREATE TABLE `File` (`File` CHAR(72) NOT NULL, `Component_` CHAR(72) NOT NULL, `FileName` CHAR(255) NOT NULL, `FileSize` LONG NOT NULL PRIMARY KEY `File`)");
        Run(db, "CREATE TABLE `Media` (`DiskId` SHORT NOT NULL, `Cabinet` CHAR(255) PRIMARY KEY `DiskId`)");

        Run(db, "INSERT INTO `Directory` (`Directory`, `DefaultDir`) VALUES ('TARGETDIR', 'SourceDir')");
        string[,] folders = { { "Engine", "TARGETDIR", "Engine" }, { "Version", "Engine", "v283|v2.8.3" }, { "Common", "TARGETDIR", "Common" } };
        for (int i = 0; i < folders.GetLength(0); i++) Run(db, "INSERT INTO `Directory` (`Directory`, `Directory_Parent`, `DefaultDir`) VALUES ('" + folders[i, 0] + "', '" + folders[i, 1] + "', '" + folders[i, 2] + "')");

        // The key in the cabinet, the folder, the name and the size of each file.
        string[,] files = { { "core", "Version", "PHYSXC~1.DLL|PhysXCore.dll", "3032416" }, { "cooking", "Version", "PhysXCooking.dll", "100000" },
                            { "cudart", "Common", "cudart32_30_9.dll", "50000" } };
        for (int i = 0; i < files.GetLength(0); i++)
        {
            string key = files[i, 0];
            Run(db, "INSERT INTO `Component` (`Component`, `Directory_`) VALUES ('" + key + "', '" + files[i, 1] + "')");
            Run(db, "INSERT INTO `File` (`File`, `Component_`, `FileName`, `FileSize`) VALUES ('" + key + "', '" + key + "', '" + files[i, 2] + "', " + files[i, 3] + ")");
        }
        Run(db, "INSERT INTO `Media` (`DiskId`, `Cabinet`) VALUES (1, '#test.cab')");

        uint view;
        Check(MsiDatabaseOpenViewW(db, "INSERT INTO `_Streams` (`Name`, `Data`) VALUES ('test.cab', ?)", out view));
        uint record = MsiCreateRecord(1);
        Check(MsiRecordSetStreamW(record, 1, cab));
        Check(MsiViewExecute(view, record));
        MsiCloseHandle(record);
        MsiCloseHandle(view);
        Check(MsiDatabaseCommit(db));
        MsiCloseHandle(db);
    }

    static void Run(uint db, string query)
    {
        uint view;
        uint result = MsiDatabaseOpenViewW(db, query, out view);
        if (result == 0) result = MsiViewExecute(view, 0);
        if (result != 0) throw new InvalidOperationException("Error " + result + " from: " + query);
        MsiCloseHandle(view);
    }

    static void Check(uint result) { if (result != 0) throw new InvalidOperationException("Windows Installer error " + result + "."); }

    [DllImport("msi.dll", CharSet = CharSet.Unicode)] static extern uint MsiOpenDatabaseW(string path, IntPtr persist, out uint database);
    [DllImport("msi.dll", CharSet = CharSet.Unicode)] static extern uint MsiDatabaseOpenViewW(uint database, string query, out uint view);
    [DllImport("msi.dll")] static extern uint MsiViewExecute(uint view, uint record);
    [DllImport("msi.dll")] static extern uint MsiCreateRecord(uint fields);
    [DllImport("msi.dll", CharSet = CharSet.Unicode)] static extern uint MsiRecordSetStreamW(uint record, uint field, string path);
    [DllImport("msi.dll")] static extern uint MsiDatabaseCommit(uint database);
    [DllImport("msi.dll")] static extern uint MsiCloseHandle(uint handle);
}
