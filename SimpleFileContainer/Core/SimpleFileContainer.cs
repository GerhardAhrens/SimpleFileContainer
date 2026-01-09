namespace SimpleFileContainer.Core
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Security.Cryptography;
    using System.Text;
    using System.Text.RegularExpressions;

    public sealed class SecureIndexedContainer : IDisposable
    {
        private const string MAGIC = "SFC4";

        private const int SaltSize = 16;
        private const int KeySize = 32;
        private const int NonceSize = 12;
        private const int TagSize = 16;
        private const int Iterations = 150_000;

        private readonly string _path;
        private byte[] _salt;
        private byte[] _key;
        private readonly List<FileEntry> _FileEntries = new();

        private bool _disposed;

        // ============================================================
        // Konstruktoren
        // ============================================================

        public SecureIndexedContainer(string path, string password)
        {
            _path = path;

            if (!File.Exists(path))
            {
                _salt = RandomNumberGenerator.GetBytes(SaltSize);
                _key = DeriveKey(password, _salt);
                CreateNew();
            }
            else
            {
                Load(password);
            }
        }

        private SecureIndexedContainer(string path, byte[] key, byte[] salt)
        {
            _path = path;
            _key = key;
            _salt = salt;
            CreateNew();
        }

        // ============================================================
        // Header
        // ============================================================

        private void CreateNew()
        {
            using var fs = File.Create(_path);
            using var bw = new BinaryWriter(fs);

            bw.Write(Encoding.ASCII.GetBytes(MAGIC));
            bw.Write(_salt.Length);
            bw.Write(_salt);
            bw.Write((long)0);
        }

        private void Load(string password)
        {
            using var fs = File.OpenRead(_path);
            using var br = new BinaryReader(fs);

            if (Encoding.ASCII.GetString(br.ReadBytes(4)) != MAGIC)
                throw new InvalidDataException("Ungültiger Container.");

            int saltLen = br.ReadInt32();
            _salt = br.ReadBytes(saltLen);
            _key = DeriveKey(password, _salt);

            long indexOffset = br.ReadInt64();
            if (indexOffset == 0)
                return;

            fs.Seek(indexOffset, SeekOrigin.Begin);
            int count = br.ReadInt32();

            for (int i = 0; i < count; i++)
            {
                int pathLen = br.ReadInt32();
                string path = Encoding.UTF8.GetString(br.ReadBytes(pathLen));

                _FileEntries.Add(new FileEntry
                {
                    Path = path,
                    Offset = br.ReadInt64(),
                    Length = br.ReadInt64(),
                    Deleted = br.ReadBoolean()
                });
            }
        }

        // ============================================================
        // Öffentliche API
        // ============================================================

        public IEnumerable<string> ListDirectory(string directory)
        {
            directory = NormalizePath(directory);
            if (directory.Length > 0)
                directory += "/";

            return _FileEntries
                .Where(e => !e.Deleted && e.Path.StartsWith(directory, StringComparison.CurrentCultureIgnoreCase))
                .Select(e => e.Path.Substring(directory.Length).Split('/')[0])
                .Distinct();
        }

        [System.Runtime.Versioning.SupportedOSPlatform("windows10.0")]
        public void AddFile(string path, byte[] data)
        {
            path = NormalizePath(path);

            if (_FileEntries.Any(e => e.Path == path && !e.Deleted))
                throw new IOException("Datei existiert bereits.");

            byte[] nonce = RandomNumberGenerator.GetBytes(NonceSize);
            byte[] tag = new byte[TagSize];
            byte[] cipher = new byte[data.Length];

#pragma warning disable SYSLIB0053 // Typ oder Element ist veraltet
            using (var aes = new AesGcm(_key))
            {
                aes.Encrypt(nonce, data, cipher, tag);
            }
#pragma warning restore SYSLIB0053 // Typ oder Element ist veraltet

            long offset;

            using (var fs = new FileStream(_path, FileMode.Open, FileAccess.ReadWrite))
            {
                fs.Seek(0, SeekOrigin.End);
                offset = fs.Position;
                fs.Write(nonce);
                fs.Write(tag);
                fs.Write(cipher);
            }

            _FileEntries.Add(new FileEntry
            {
                Path = path,
                Offset = offset,
                Length = nonce.Length + tag.Length + cipher.Length,
                PlainSize = data.Length,
                CreatedUtc = DateTime.UtcNow,
                ModifiedUtc = DateTime.UtcNow
            });

            SaveIndex();
        }

        [System.Runtime.Versioning.SupportedOSPlatform("windows10.0")]
        public byte[] ReadFile(string path)
        {
            path = NormalizePath(path);

            var entry = _FileEntries.First(e => e.Path == path && !e.Deleted);

            using var fs = File.OpenRead(_path);
            fs.Seek(entry.Offset, SeekOrigin.Begin);

            byte[] nonce = new byte[NonceSize];
            byte[] tag = new byte[TagSize];
            byte[] cipher = new byte[entry.Length - NonceSize - TagSize];

            fs.ReadExactly(nonce);
            fs.ReadExactly(tag);
            fs.ReadExactly(cipher);

            byte[] plain = new byte[cipher.Length];

#pragma warning disable SYSLIB0053 // Typ oder Element ist veraltet
            using (var aes = new AesGcm(_key))
            {
                aes.Decrypt(nonce, cipher, tag, plain);
            }
#pragma warning restore SYSLIB0053 // Typ oder Element ist veraltet

            return plain;
        }

        public void DeleteFile(string path)
        {
            path = NormalizePath(path);
            _FileEntries.First(e => e.Path == path && !e.Deleted).Deleted = true;
            SaveIndex();
        }

        public void RenameFile(string oldPath, string newPath)
        {
            oldPath = NormalizePath(oldPath);
            newPath = NormalizePath(newPath);

            if (_FileEntries.Any(e => e.Path == newPath && !e.Deleted))
            {
                throw new IOException("Ziel existiert bereits.");
            }

            _FileEntries.First(e => e.Path == oldPath && !e.Deleted).Path = newPath;
            SaveIndex();
        }

        public IEnumerable<string> ListAllFiles()
        {
            return _FileEntries.Where(e => !e.Deleted).Select(e => e.Path).OrderBy(p => p).ToArray();
        }

        public IEnumerable<string> ListAllDirectories()
        {
            var dirs = new HashSet<string>(StringComparer.Ordinal);

            foreach (var entry in _FileEntries.Where(e => !e.Deleted))
            {
                string path = entry.Path;

                int index;
                while ((index = path.LastIndexOf('/')) > 0)
                {
                    path = path.Substring(0, index);
                    dirs.Add(path);
                }
            }

            return dirs.OrderBy(d => d).ToArray();
        }

        public IEnumerable<string> FindFiles(string pattern)
        {
            if (string.IsNullOrWhiteSpace(pattern))
            {
                throw new ArgumentException(nameof(pattern));
            }

            pattern = pattern.Replace('\\', '/').Trim();

            // Wenn kein Ordner angegeben → rekursiv
            if (!pattern.Contains('/'))
            {
                pattern = "**/" + pattern;
            }

            var regex = WildcardToRegex(pattern);

            return _FileEntries.Where(e => e.Deleted == false && regex.IsMatch(e.Path)).Select(e => e.Path).OrderBy(p => p).ToArray();
        }

        public IEnumerable<string> FindFiles(FileQuery query)
        {
            if (query is null)
                throw new ArgumentNullException(nameof(query));

            string pattern = query.Pattern.Replace('\\', '/').Trim();
            if (!pattern.Contains('/'))
                pattern = "**/" + pattern;

            var regex = WildcardToRegex(pattern);

            return _FileEntries
                .Where(e => !e.Deleted)
                .Where(e => regex.IsMatch(e.Path))
                .Where(e => !query.MinSize.HasValue || e.PlainSize >= query.MinSize.Value)
                .Where(e => !query.MaxSize.HasValue || e.PlainSize <= query.MaxSize.Value)
                .Where(e => !query.CreatedAfterUtc.HasValue || e.CreatedUtc >= query.CreatedAfterUtc.Value)
                .Where(e => !query.CreatedBeforeUtc.HasValue || e.CreatedUtc <= query.CreatedBeforeUtc.Value)
                .Where(e => !query.ModifiedAfterUtc.HasValue || e.ModifiedUtc >= query.ModifiedAfterUtc.Value)
                .Where(e => !query.ModifiedBeforeUtc.HasValue || e.ModifiedUtc <= query.ModifiedBeforeUtc.Value)
                .Select(e => e.Path)
                .OrderBy(p => p)
                .ToArray();
        }

        // ============================================================
        // Compact / Repack
        // ============================================================

        public void Compact()
        {
            string tmp = _path + ".tmp";

            using (var clone = new SecureIndexedContainer(tmp, _key, _salt))
            {
                foreach (var e in this._FileEntries.Where(e => !e.Deleted))
                {
                    clone.AddFile(e.Path, ReadFile(e.Path));
                }
            }

            File.Replace(tmp, _path, null);

            this._FileEntries.Clear();
            this.LoadInternal();
        }

        private void LoadInternal()
        {
            using var fs = File.OpenRead(_path);
            using var br = new BinaryReader(fs);

            // MAGIC
            string magic = Encoding.ASCII.GetString(br.ReadBytes(4));
            if (magic != MAGIC)
                throw new InvalidDataException("Ungültiger Container.");

            // Salt
            int saltLen = br.ReadInt32();
            br.ReadBytes(saltLen); // Salt überspringen (Key existiert bereits)

            // IndexOffset
            long indexOffset = br.ReadInt64();
            if (indexOffset <= 0 || indexOffset >= fs.Length)
                return; // kein Index vorhanden

            // Zum Index springen
            fs.Seek(indexOffset, SeekOrigin.Begin);

            if (fs.Position + sizeof(int) > fs.Length)
                throw new InvalidDataException("Index beschädigt.");

            int count = br.ReadInt32();

            _FileEntries.Clear();

            for (int i = 0; i < count; i++)
            {
                int pathLen = br.ReadInt32();
                string path = Encoding.UTF8.GetString(br.ReadBytes(pathLen));

                _FileEntries.Add(new FileEntry
                {
                    Path = path,
                    Offset = br.ReadInt64(),
                    Length = br.ReadInt64(),
                    Deleted = br.ReadBoolean(),
                    PlainSize = br.ReadInt64(),
                    CreatedUtc = DateTime.FromBinary(br.ReadInt64()),
                    ModifiedUtc = DateTime.FromBinary(br.ReadInt64()),
                });
            }
        }

        // ============================================================
        // Index
        // ============================================================

        private void SaveIndex()
        {
            using var fs = new FileStream(_path, FileMode.Open, FileAccess.ReadWrite);
            using var bw = new BinaryWriter(fs);

            long indexOffset = fs.Length;
            fs.Seek(indexOffset, SeekOrigin.Begin);

            bw.Write(_FileEntries.Count);

            foreach (var e in _FileEntries)
            {
                byte[] pathBytes = Encoding.UTF8.GetBytes(e.Path);
                bw.Write(pathBytes.Length);
                bw.Write(pathBytes);
                bw.Write(e.Offset);
                bw.Write(e.Length);
                bw.Write(e.Deleted);
                bw.Write(e.PlainSize);
                bw.Write(e.CreatedUtc.ToBinary());
                bw.Write(e.ModifiedUtc.ToBinary());
            }

            fs.Seek(4 + sizeof(int) + _salt.Length, SeekOrigin.Begin);
            bw.Write(indexOffset);
        }

        // ============================================================
        // Hilfsfunktionen
        // ============================================================

        private static string NormalizePath(string path)
        {
            path = path.Replace('\\', '/').Trim('/');
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("Ungültiger Pfad.");
            return path;
        }

        private static byte[] DeriveKey(string password, byte[] salt)
        {
            byte[] pw = Encoding.UTF8.GetBytes(password);
            try
            {
                return Rfc2898DeriveBytes.Pbkdf2(
                    pw,
                    salt,
                    Iterations,
                    HashAlgorithmName.SHA256,
                    KeySize);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(pw);
            }
        }

        private static System.Text.RegularExpressions.Regex WildcardToRegex(string pattern)
        {
            // Escape Regex-Zeichen
            string regex = System.Text.RegularExpressions.Regex.Escape(pattern);

            // **/ = beliebige Verzeichnistiefe
            regex = regex.Replace(@"\*\*/", @"(.*/)?");

            // * = beliebige Zeichen (außer /)
            regex = regex.Replace(@"\*", @"[^/]*");

            // ? = genau ein Zeichen (außer /)
            regex = regex.Replace(@"\?", @"[^/]");

            return new Regex("^" + regex + "$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        }

        public void Dispose()
        {
            if (this._disposed)
            {
                return;
            }

            CryptographicOperations.ZeroMemory(_key);

            this._disposed = true;
        }

    }

    internal sealed class FileEntry
    {
        public string Path = string.Empty;
        public long Offset;
        public long Length;      // verschlüsselte Länge
        public long PlainSize;   // 🔹 NEU: Originalgröße
        public DateTime CreatedUtc; // 🔹 NEU
        public DateTime ModifiedUtc; // 🔹 NEU
        public bool Deleted;
    }

    public sealed class FileQuery
    {
        public string Pattern { get; init; } = "**/*";

        public long? MinSize { get; init; }
        public long? MaxSize { get; init; }

        public DateTime? CreatedAfterUtc { get; init; }
        public DateTime? CreatedBeforeUtc { get; init; }

        public DateTime? ModifiedAfterUtc { get; init; }
        public DateTime? ModifiedBeforeUtc { get; init; }
    }
}
