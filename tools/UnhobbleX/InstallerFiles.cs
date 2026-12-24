// Reads the PhysX files out of the PhysX installer of a game. Nothing in that installer runs.
// This code opens the installer database for reading only. The Windows cabinet reader then unpacks its cabinets.
// It does not give the installer to Windows Installer, because a game folder is not a trusted place.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace UnhobbleX
{
    static class InstallerFiles
    {
        const long MaxFileSize = 100 * 1024 * 1024;   // no PhysX file is near this size

        // Writes the core, the cooking library and the CUDA runtime DLLs of the installer under folder.
        // Each file goes into the folders that the installer names for it, for example Engine\v2.8.3.
        internal static void Unpack(string msi, string folder)
        {
            uint db;
            Check(MsiOpenDatabaseW(msi, IntPtr.Zero, out db));   // IntPtr.Zero opens it for reading only
            try
            {
                var dirs = new Dictionary<string, string[]>(StringComparer.Ordinal);
                foreach (var r in Rows(db, "SELECT `Directory`, `Directory_Parent`, `DefaultDir` FROM `Directory`", 3)) dirs[r[0]] = new[] { r[1], r[2] };
                var components = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var r in Rows(db, "SELECT `Component`, `Directory_` FROM `Component`", 2)) components[r[0]] = r[1];

                var wanted = new Dictionary<string, string>(StringComparer.Ordinal);   // name in the cabinet (the File key) to the path to write
                foreach (var r in Rows(db, "SELECT `File`, `Component_`, `FileName`, `FileSize` FROM `File`", 4))
                {
                    string name = LongName(r[2]), dir; long size;
                    if (!IsPhysXFile(name) || !long.TryParse(r[3], out size) || size > MaxFileSize || !components.TryGetValue(r[1], out dir)) continue;
                    string target = Path.Combine(folder, FolderPath(dirs, dir));
                    Directory.CreateDirectory(target);
                    wanted[r[0]] = Path.Combine(target, name);
                }

                int disk = 0;
                foreach (var r in Rows(db, "SELECT `Cabinet` FROM `Media`", 1))
                {
                    string cabinet = r[0];
                    if (cabinet.Length == 0) continue;
                    if (cabinet.StartsWith("#", StringComparison.Ordinal)) cabinet = CopyStream(db, Plain(cabinet.Substring(1)), Path.Combine(folder, "disk" + disk++ + ".cab"));
                    else cabinet = Path.Combine(Path.GetDirectoryName(msi), Plain(cabinet));   // a cabinet file next to the installer
                    Extract(cabinet, wanted);
                }
            }
            finally { MsiCloseHandle(db); }
        }

        static bool IsPhysXFile(string name)
        {
            if (!IsPlain(name)) return false;
            return string.Equals(name, "PhysXCore.dll", StringComparison.OrdinalIgnoreCase) || string.Equals(name, "PhysXCooking.dll", StringComparison.OrdinalIgnoreCase)
                || (name.IndexOf("cudart", StringComparison.OrdinalIgnoreCase) >= 0 && name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase));
        }

        // A file or folder name without a path in it.
        static bool IsPlain(string name) { return name.Length > 0 && name != "." && name != ".." && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && name.IndexOf('\'') < 0; }

        static string Plain(string name)
        {
            if (!IsPlain(name)) throw new InvalidDataException("The installer names a file that is not a plain file name.");
            return name;
        }

        // The installer writes a name as "short|long".
        static string LongName(string name) { return name.Substring(name.IndexOf('|') + 1); }

        // The folders of one directory, below the root of the installer. DefaultDir is "name" or "target:source".
        // The source names count, as in an administrative install, and "." adds no folder.
        static string FolderPath(Dictionary<string, string[]> dirs, string key)
        {
            string path = "";
            string[] row;
            for (int depth = 0; depth < 32 && dirs.TryGetValue(key, out row) && row[0].Length > 0 && row[0] != key; depth++, key = row[0])
            {
                string name = LongName(row[1].Substring(row[1].IndexOf(':') + 1));
                if (name != ".") path = Path.Combine(IsPlain(name) ? name : "files", path);
            }
            return path;
        }

        static void Check(uint result) { if (result != 0) throw new InvalidDataException("Windows Installer cannot read the file (error " + result + ")."); }

        static List<string[]> Rows(uint db, string query, int fields)
        {
            var rows = new List<string[]>();
            uint view;
            Check(MsiDatabaseOpenViewW(db, query, out view));
            try
            {
                Check(MsiViewExecute(view, 0));
                while (true)
                {
                    uint record;
                    uint result = MsiViewFetch(view, out record);
                    if (result == 259) break;   // ERROR_NO_MORE_ITEMS
                    Check(result);
                    try
                    {
                        var row = new string[fields];
                        for (int i = 0; i < fields; i++)
                        {
                            var value = new StringBuilder(1024); uint size = 1024;
                            Check(MsiRecordGetStringW(record, (uint)(i + 1), value, ref size));
                            row[i] = value.ToString();
                        }
                        rows.Add(row);
                    }
                    finally { MsiCloseHandle(record); }
                }
            }
            finally { MsiCloseHandle(view); }
            return rows;
        }

        // Writes a cabinet that the installer holds to a file.
        static string CopyStream(uint db, string name, string path)
        {
            uint view, record;
            Check(MsiDatabaseOpenViewW(db, "SELECT `Data` FROM `_Streams` WHERE `Name`='" + name + "'", out view));
            try
            {
                Check(MsiViewExecute(view, 0));
                Check(MsiViewFetch(view, out record));
                try
                {
                    var buffer = new byte[1 << 16];
                    using (var file = File.Create(path))
                        while (true)
                        {
                            uint size = (uint)buffer.Length;
                            Check(MsiRecordReadStream(record, 1, buffer, ref size));
                            if (size == 0) break;
                            file.Write(buffer, 0, (int)size);
                        }
                }
                finally { MsiCloseHandle(record); }
            }
            finally { MsiCloseHandle(view); }
            return path;
        }

        // Unpacks the wanted files of one cabinet. The reader skips each other file.
        static void Extract(string cabinet, Dictionary<string, string> wanted)
        {
            string failure = null;
            CabinetCallback callback = (context, notification, param1, param2) =>
            {
                try
                {
                    if (notification == 0x11)   // a file in the cabinet: param1 is a FILE_IN_CABINET_INFO
                    {
                        string target;
                        if (!wanted.TryGetValue(Marshal.PtrToStringUni(Marshal.ReadIntPtr(param1)), out target)) return 2;   // skip it
                        if (target.Length >= 260) throw new PathTooLongException(target);
                        // FullTargetName comes after a pointer, two 32 bit numbers and three 16 bit numbers.
                        Marshal.Copy((target + "\0").ToCharArray(), 0, IntPtr.Add(param1, IntPtr.Size + 14), target.Length + 1);
                        return 1;   // unpack it
                    }
                    if (notification == 0x13)   // the reader wrote a file: param1 is a FILEPATHS, with the error after two pointers
                    {
                        int code = Marshal.ReadInt32(param1, 2 * IntPtr.Size);
                        if (code != 0) failure = "Windows error " + code;
                        return (uint)code;
                    }
                    return notification == 0x12 ? 2u : 0u;   // a cabinet that continues in a second file is an error
                }
                catch (Exception ex) { failure = ex.Message; return 0; }   // 0 stops the reader. An exception must not reach Windows.
            };
            bool done = SetupIterateCabinetW(cabinet, 0, callback, IntPtr.Zero);
            int error = Marshal.GetLastWin32Error();
            GC.KeepAlive(callback);
            if (!done && failure == null) failure = "Windows error " + error;
            if (failure != null) throw new InvalidDataException("Windows cannot read the cabinet (" + failure + ").");
        }

        delegate uint CabinetCallback(IntPtr context, uint notification, IntPtr param1, IntPtr param2);

        [DllImport("msi.dll", CharSet = CharSet.Unicode)] static extern uint MsiOpenDatabaseW(string path, IntPtr persist, out uint database);
        [DllImport("msi.dll", CharSet = CharSet.Unicode)] static extern uint MsiDatabaseOpenViewW(uint database, string query, out uint view);
        [DllImport("msi.dll")] static extern uint MsiViewExecute(uint view, uint record);
        [DllImport("msi.dll")] static extern uint MsiViewFetch(uint view, out uint record);
        [DllImport("msi.dll", CharSet = CharSet.Unicode)] static extern uint MsiRecordGetStringW(uint record, uint field, StringBuilder value, ref uint size);
        [DllImport("msi.dll")] static extern uint MsiRecordReadStream(uint record, uint field, byte[] buffer, ref uint size);
        [DllImport("msi.dll")] static extern uint MsiCloseHandle(uint handle);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool SetupIterateCabinetW(string cabinet, uint reserved, CabinetCallback callback, IntPtr context);
    }
}
