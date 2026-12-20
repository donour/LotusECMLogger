using System.Buffers.Binary;

namespace LotusECMLogger.Tests
{
    /// <summary>
    /// A corrupt CRP must fail with <see cref="InvalidDataException"/>, the one type callers expect, and must not make
    /// the unpacker allocate more than the file itself could justify. Every damaged file here has its 16-bit checksum
    /// corrected, since a checksum that short does not keep corruption out.
    /// </summary>
    public sealed class CrpUnpackerCorruptionTests : IDisposable
    {
        private const int ChunkTable = 4;
        private const int EcuDataInChunk = 64;

        private readonly string workDir =
            Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "CrpUnpackerCorruptionTests", Guid.NewGuid().ToString("N"))).FullName;

        private readonly byte[] valid;

        public CrpUnpackerCorruptionTests()
        {
            string cal = Path.Combine(workDir, "tune.cpt"), prog = Path.Combine(workDir, "firmware.bin"), crp = Path.Combine(workDir, "both.crp");
            File.WriteAllBytes(cal, Enumerable.Range(0, 512).Select(i => (byte)(i % 251)).ToArray());
            File.WriteAllBytes(prog, Enumerable.Range(0, 1024).Select(i => (byte)(i % 241)).ToArray());
            Assert.True(CrpCreator.Create(crp, CrpCreator.EcuType.T6, cal, prog));
            valid = File.ReadAllBytes(crp);
        }

        public void Dispose()
        {
            try { Directory.Delete(workDir, recursive: true); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }

        // ── Layout helpers ───────────────────────────────────────────────────────────────

        private static uint Read(byte[] crp, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(crp.AsSpan(offset));
        private static void Write(byte[] crp, int offset, uint value) => BinaryPrimitives.WriteUInt32LittleEndian(crp.AsSpan(offset), value);
        private static int ChunkOffset(byte[] crp, int chunk) => (int)Read(crp, ChunkTable + 8 * chunk);

        private static byte[] FixChecksum(byte[] crp)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(crp.AsSpan(crp.Length - 2), (ushort)crp[..^2].Sum(b => b));
            return crp;
        }

        private byte[] Damage(Action<byte[]> change)
        {
            byte[] crp = (byte[])valid.Clone();
            change(crp);
            return FixChecksum(crp);
        }

        private static void AssertRejected(byte[] crp) => Assert.Throws<InvalidDataException>(() => CrpUnpacker.Parse(crp));

        /// <summary>Replaces a big-endian word of chunk 1's decrypted data. In CBC, flipping bits of one ciphertext
        /// block flips the same bits of the next plain block (and scrambles its own), so no key is needed.</summary>
        private static void SetPlainWord(byte[] crp, int plainOffset, uint oldValue, uint newValue)
        {
            int position = ChunkOffset(crp, 1) + EcuDataInChunk + plainOffset - 8;
            uint word = BinaryPrimitives.ReadUInt32BigEndian(crp.AsSpan(position));
            BinaryPrimitives.WriteUInt32BigEndian(crp.AsSpan(position), word ^ oldValue ^ newValue);
        }

        // ── Tests ────────────────────────────────────────────────────────────────────────

        [Fact]
        public void TheUndamagedContainerParses()
        {
            // Keeps the rest honest: each case below fails for its own damage, not for how the fixture is built.
            var contents = CrpUnpacker.Parse(FixChecksum((byte[])valid.Clone()));
            Assert.Equal(["tune.cpt", "firmware.bin"], contents.Chunks.Select(c => c.Name));
            Assert.Equal([512, 1024], contents.Chunks.Select(c => c.Data.Length));
        }

        [Theory]
        [InlineData(0u)]
        [InlineData(1_000_000u)]
        [InlineData(0x7FFFFFFFu)]
        [InlineData(0x80000000u)]
        [InlineData(0xFFFFFFFFu)]
        public void RejectsAChunkCountTheFileCannotHold(uint count) => AssertRejected(Damage(crp => Write(crp, 0, count)));

        [Fact]
        public void ABadChunkCountAllocatesNothingForTheTable()
        {
            byte[] crp = Damage(c => Write(c, 0, 10_000_000));
            long before = GC.GetAllocatedBytesForCurrentThread();
            AssertRejected(crp);
            Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 1_000_000);
        }

        [Theory]
        [InlineData(0, 0x7FFFFFFFu, 0x7FFFFFFFu)]
        [InlineData(1, 0x7FFFFFF0u, 0x20u)]         // the sum passes int.MaxValue
        [InlineData(1, 0xFFFFFFFFu, 2u)]
        [InlineData(1, 8u, 0xFFFFFFFFu)]
        [InlineData(0, 0u, 0u)]                     // an empty TOC
        [InlineData(0, 0u, 3u)]
        [InlineData(2, 0u, 0u)]
        public void RejectsABadChunkRange(int chunk, uint offset, uint size) => AssertRejected(Damage(crp =>
        {
            Write(crp, ChunkTable + 8 * chunk, offset);
            Write(crp, ChunkTable + 8 * chunk + 4, size);
        }));

        [Theory]
        [InlineData(0, 0xFFFFFFFFu)]                // list count
        [InlineData(0, 0x7FFFFFFFu)]
        [InlineData(0, 1000u)]
        [InlineData(4, 0xFFFFFFFFu)]                // list 0 offset
        [InlineData(4, 0x7FFFFFFEu)]
        [InlineData(8, 0x7FFFFFFFu)]                // list 0 size
        [InlineData(8, 0x80000000u)]
        [InlineData(8, 0u)]
        [InlineData(16, 0x10000u)]                  // list 1 size
        public void RejectsATableOfContentsThatLeavesItsChunk(int field, uint value) =>
            AssertRejected(Damage(crp => Write(crp, ChunkOffset(crp, 0) + field, value)));

        [Theory]
        [InlineData(0x7FFFFFF8u)]                   // 12 + size passes int.MaxValue
        [InlineData(0xFFFFFFFFu)]
        [InlineData(0x80000000u)]
        [InlineData(0u)]                            // smaller than the 64-byte ECU header
        [InlineData(63u)]
        [InlineData(0x10000u)]
        public void RejectsAnEcuDataSizeOutsideItsChunk(uint plainSize) => AssertRejected(Damage(crp =>
        {
            // Both size fields agree, so only the bounds can catch it.
            SetPlainWord(crp, 8, 512 + 64, plainSize);
            SetPlainWord(crp, 12 + 36, 512, unchecked(plainSize - 64));
        }));

        [Fact]
        public void RejectsEncryptedDataTooShortForItsHeader() =>
            AssertRejected(Damage(crp => Write(crp, ChunkTable + 8 + 4, EcuDataInChunk + 16)));

        [Fact]
        public void RejectsChunksThatTogetherExceedTheFile()
        {
            // 200 table entries naming the same valid 100 KB chunk: each is in bounds, but unpacking all of them
            // would take 200 times the file's size.
            string cal = Path.Combine(workDir, "large.cpt"), path = Path.Combine(workDir, "large.crp");
            File.WriteAllBytes(cal, Enumerable.Repeat((byte)0x5A, 100_000).ToArray());
            Assert.True(CrpCreator.Create(path, CrpCreator.EcuType.T6, cal));
            byte[] source = File.ReadAllBytes(path);

            const int Entries = 200;
            int shift = 8 * (Entries - 2);
            byte[] crp = new byte[source.Length + shift];
            source.AsSpan(20).CopyTo(crp.AsSpan(20 + shift));
            Write(crp, 0, Entries);
            for (int i = 0; i < Entries; i++)
            {
                int from = ChunkTable + 8 * Math.Min(i, 1);
                Write(crp, ChunkTable + 8 * i, Read(source, from) + (uint)shift);
                Write(crp, ChunkTable + 8 * i + 4, Read(source, from + 4));
            }
            FixChecksum(crp);
            long before = GC.GetAllocatedBytesForCurrentThread();
            AssertRejected(crp);
            Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 2_000_000);
        }

        [Fact]
        public void RandomDamageOnlyEverThrowsInvalidData()
        {
            var random = new Random(20261220);
            uint[] extremes = [0, 1, 3, 0x7FFFFFFF, 0x80000000, 0xFFFFFFFF, 0xFFFFFFF8, 0x7FFFFFF0, (uint)valid.Length];
            int toc = ChunkOffset(valid, 0), firstChunk = ChunkOffset(valid, 1);
            var escaped = new SortedDictionary<string, int>();
            int rejected = 0;
            for (int run = 0; run < 3000; run++)
            {
                byte[] crp = (byte[])valid.Clone();
                if (random.Next(10) == 0) crp = crp[..random.Next(2, crp.Length)];
                for (int edits = random.Next(1, 4); edits > 0; edits--)
                {
                    // Mostly the fields that steer the parser: the chunk table, the TOC's own table, the first chunk.
                    int at = random.Next(4) switch
                    {
                        0 => 4 * random.Next(7),
                        1 => toc + 4 * random.Next(6),
                        2 => firstChunk + random.Next(EcuDataInChunk + 80),
                        _ => random.Next(crp.Length),
                    };
                    if (at + 4 > crp.Length) continue;
                    if (random.Next(2) == 0) Write(crp, at, extremes[random.Next(extremes.Length)]);
                    else crp[at + random.Next(4)] = (byte)random.Next(256);
                }
                FixChecksum(crp);
                try { CrpUnpacker.Parse(crp); }
                catch (InvalidDataException) { rejected++; }
                catch (Exception ex) { escaped[ex.GetType().Name] = escaped.GetValueOrDefault(ex.GetType().Name) + 1; }
            }
            Assert.True(escaped.Count == 0, string.Join(", ", escaped.Select(e => $"{e.Value} {e.Key}")));
            Assert.InRange(rejected, 1000, 3000);
        }
    }
}
