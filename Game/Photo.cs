using System;
using System.Globalization;
#if !BROWSER
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
#endif

namespace GameProject {
    /// <summary>Saves a picture in the Pictures folder, or as a download in the browser.</summary>
    public static class Photo {
        public static string NameFor(string subject) => string.Create(CultureInfo.InvariantCulture, $"{subject} {DateTime.Now:yyyy-MM-dd HH-mm-ss}");

#if !BROWSER
        /// <summary>Where the pictures go. Some systems don't have a Pictures folder, so they end up next to the game.</summary>
        public static string Folder {
            get {
                string pictures = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
                return Path.Combine(pictures.Length > 0 ? pictures : AppDomain.CurrentDomain.BaseDirectory, "Microcosm");
            }
        }

        /// <summary>Writes a png out of 4 bytes per pixel. The alpha is left out.</summary>
        public static void Save(string folder, string name, byte[] pixels, int width, int height) {
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, name + ".png");
            for (int i = 2; File.Exists(path); i++) path = Path.Combine(folder, $"{name} ({i}).png");

            using FileStream file = File.Create(path);
            file.Write([0x89, (byte)'P', (byte)'N', (byte)'G', 13, 10, 26, 10]);
            var header = new byte[13];
            BinaryPrimitives.WriteInt32BigEndian(header, width);
            BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
            header[8] = 8;
            header[9] = 2;
            Chunk(file, "IHDR"u8, header);
            using var packed = new MemoryStream();
            using (var zip = new ZLibStream(packed, CompressionLevel.Optimal, true)) {
                var row = new byte[1 + width * 3];
                // Every row is stored as the difference with the pixel on the left.
                row[0] = 1;
                for (int y = 0; y < height; y++) {
                    int from = y * width * 4;
                    for (int x = 0; x < width; x++, from += 4) {
                        for (int k = 0; k < 3; k++) row[1 + x * 3 + k] = (byte)(pixels[from + k] - (x > 0 ? pixels[from + k - 4] : 0));
                    }
                    zip.Write(row);
                }
            }
            Chunk(file, "IDAT"u8, packed.GetBuffer().AsSpan(0, (int)packed.Length));
            Chunk(file, "IEND"u8, []);
        }
        static void Chunk(Stream to, ReadOnlySpan<byte> kind, ReadOnlySpan<byte> data) {
            Span<byte> number = stackalloc byte[4];
            BinaryPrimitives.WriteInt32BigEndian(number, data.Length);
            to.Write(number);
            to.Write(kind);
            to.Write(data);
            BinaryPrimitives.WriteUInt32BigEndian(number, ~Crc(data, Crc(kind, uint.MaxValue)));
            to.Write(number);
        }
        static uint Crc(ReadOnlySpan<byte> data, uint crc) {
            foreach (byte b in data) crc = _crc[(byte)(crc ^ b)] ^ (crc >> 8);
            return crc;
        }
        static readonly uint[] _crc = CrcTable();
        static uint[] CrcTable() {
            var table = new uint[256];
            for (uint i = 0; i < table.Length; i++) {
                uint c = i;
                for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xedb88320 ^ (c >> 1) : c >> 1;
                table[i] = c;
            }
            return table;
        }
#endif
    }
}
