using System;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Text;

namespace QianNote
{
    internal sealed class Notebook
    {
        internal readonly string Home, Draft, ArchiveDir, Layout;
        static readonly Encoding Utf8 = new UTF8Encoding(false, true);
        internal Notebook(string path)
        {
            Home = path;
            Draft = Path.Combine(Home, "draft.md");
            ArchiveDir = Path.Combine(Home, "Archive");
            Layout = Path.Combine(Home, "layout.txt");
            Directory.CreateDirectory(Home);
        }

        internal string Load()
        {
            try { return Read(Draft); }
            catch (FileNotFoundException) { return ""; }
        }
        internal static string Read(string path) { return File.ReadAllText(path, Utf8); }

        // Stage the new bytes alongside the original, then commit in one rename.
        internal static void Write(string path, string text)
        {
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            byte[] bytes = Utf8.GetBytes(text);
            try
            {
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        internal string Archive(string text)
        {
            if (String.IsNullOrWhiteSpace(text)) return null;
            Write(Draft, text);
            Directory.CreateDirectory(ArchiveDir);
            string name = DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss-fff", CultureInfo.InvariantCulture);
            string dest = Path.Combine(ArchiveDir, name + ".md");
            if (File.Exists(dest)) dest = Path.Combine(ArchiveDir, name + "-" + Guid.NewGuid().ToString("N") + ".md");
            File.Move(Draft, dest);
            return dest;
        }
        internal string[] History()
        {
            Directory.CreateDirectory(ArchiveDir);
            return Directory.GetFiles(ArchiveDir, "*.md").Where(p => Path.GetExtension(p).Equals(".md", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(p => p, StringComparer.OrdinalIgnoreCase).ToArray();
        }
    }
}
