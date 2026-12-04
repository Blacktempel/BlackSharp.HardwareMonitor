// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.UI.Services;
using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace BlackSharp.HardwareMonitor.UI.Tests.Services
{
    /// <summary>
    /// Verifies the streaming screenshot format and writer lifecycle.
    /// </summary>
    [TestClass]
    public sealed class SensorScreenshotPngWriterTests
    {
        #region Public

        /// <summary>
        /// Verifies ordered RGB scanlines from separately submitted RGBA and BGRA bands.
        /// </summary>
        [TestMethod]
        public void WriteRowsKeepsChannelAndRowOrderAcrossBands()
        {
            // Arrange
            using var output = new MemoryStream();
            using var writer = new SensorScreenshotPngWriter(output, 2, 3);
            byte[] rgba =
            [
                250, 10, 90, 255, 20,  12, 80,  0,
                0xEF, 0xEF, 0xEF, 0xEF,
                15, 200, 30, 100, 16, 201, 31, 32,
            ];

            byte[] bgra = [42, 14, 8, 127,  90, 255, 5, 255];

            // Act
            writer.WriteRows(rgba, 12, 2, false);
            writer.WriteRows(bgra,  8, 1, true);
            writer.Complete();

            // Assert
            using var imageData = new MemoryStream();
            var signatureAndHeader = output.ToArray().AsSpan(0, 33);

            CollectionAssert.AreEqual(new byte[] { 0x89, 80, 78, 71, 13, 10, 26, 10 }, signatureAndHeader[..8].ToArray());
            Assert.AreEqual(2, BinaryPrimitives.ReadInt32BigEndian(signatureAndHeader[16..]));
            Assert.AreEqual(3, BinaryPrimitives.ReadInt32BigEndian(signatureAndHeader[20..]));
            Assert.AreEqual(8, signatureAndHeader[24]);
            Assert.AreEqual(2, signatureAndHeader[25]);
            CollectionAssert.AreEqual(new[] { "IHDR", "IDAT", "IEND" }, ExtractImageData(output.ToArray(), imageData));

            imageData.Position = 0;

            using var compressor = new ZLibStream(imageData, CompressionMode.Decompress);
            using var scanlines  = new MemoryStream();

            compressor.CopyTo(scanlines);

            // The first RGB triplet is literal; the second uses the channel-wise Sub filter.
            CollectionAssert.AreEqual(
                new byte[]
                {
                    1, 250,  10, 90,  26,   2, 246,
                    1,  15, 200, 30,   1,   1,   1,
                    1,   8,  14, 42, 253, 241,  48,
                },
                scanlines.ToArray());
        }

        /// <summary>
        /// Verifies that a multi-chunk image decompresses as one zlib stream.
        /// </summary>
        [TestMethod]
        public void WriteRowsFramesLargeImageDataWithoutRestartingCompression()
        {
            // Arrange
            const int Width  = 384;
            const int Height = 140;
            const int Stride = Width * 4;

            var pixels = new byte[Stride * Height];
            new Random(31).NextBytes(pixels);

            using var output = new MemoryStream();
            using var writer = new SensorScreenshotPngWriter(output, Width, Height);

            // Act
            writer.WriteRows(pixels, Stride, Height, false);
            writer.Complete();

            // Assert
            using var imageData = new MemoryStream();
            var chunkTypes = ExtractImageData(output.ToArray(), imageData);

            Assert.AreEqual("IHDR", chunkTypes[0]);
            Assert.AreEqual("IEND", chunkTypes[^1]);
            Assert.IsTrue(chunkTypes.Count(type => type == "IDAT") > 1);

            imageData.Position = 0;

            using var compressor = new ZLibStream(imageData, CompressionMode.Decompress);
            using var scanlines  = new MemoryStream();

            compressor.CopyTo(scanlines);

            var bytes = scanlines.ToArray();

            Assert.HasCount(Height * (1 + Width * 3), bytes);
            CollectionAssert.AreEqual(pixels.AsSpan(0, 3).ToArray(), bytes.AsSpan(1, 3).ToArray());
            CollectionAssert.AreEqual(
                pixels.AsSpan((Height - 1) * Stride, 3).ToArray(),
                bytes.AsSpan((Height - 1) * (1 + Width * 3) + 1, 3).ToArray());
        }

        /// <summary>
        /// Verifies that invalid rows and premature completion do not prevent finishing a valid image.
        /// </summary>
        [TestMethod]
        public void InvalidRowsDoNotAdvanceTheWriter()
        {
            // Arrange
            using var output = new MemoryStream();
            using var writer = new SensorScreenshotPngWriter(output, 1, 1);
            byte[] pixel = [0, 42, 128, 255];

            // Act and assert
            Assert.ThrowsExactly<InvalidOperationException>(writer.Complete);
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => writer.WriteRows(pixel, 4, 2, false));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => writer.WriteRows(pixel, 3, 1, false));
            Assert.ThrowsExactly<ArgumentException>(() => writer.WriteRows(new byte[3], 4, 1, false));

            writer.WriteRows(Array.Empty<byte>(), 4, 0, false);
            writer.WriteRows(pixel, 4, 1, false);
            writer.Complete();

            Assert.ThrowsExactly<InvalidOperationException>(writer.Complete);
        }

        /// <summary>
        /// Verifies that disposing an incomplete writer does not publish pending image data.
        /// </summary>
        [TestMethod]
        public void DisposeDiscardsIncompleteImageAndLeavesDestinationOpen()
        {
            // Arrange
            using var output = new MemoryStream();
            using var writer = new SensorScreenshotPngWriter(output, 1, 2);
            writer.WriteRows(new byte[4], 4, 1, false);

            // Act
            writer.Dispose();
            writer.Dispose();

            // Assert
            using var imageData = new MemoryStream();

            CollectionAssert.AreEqual(new[] { "IHDR" }, ExtractImageData(output.ToArray(), imageData));
            Assert.IsTrue(output.CanWrite);
            Assert.ThrowsExactly<ObjectDisposedException>(writer.Complete);
        }

        #endregion

        #region Private

        /// <summary>
        /// Reads chunk types and joins compressed image payloads in file order.
        /// </summary>
        /// <param name="file">The PNG generated by the writer.</param>
        /// <param name="imageData">The stream that receives concatenated IDAT payloads.</param>
        /// <returns>The chunk types in file order.</returns>
        private static string[] ExtractImageData(byte[] file, Stream imageData)
        {
            var chunkTypes = new List<string>();
            int offset = 8;

            // Read each PNG chunk and concatenate the image-data payloads.
            while (offset < file.Length)
            {
                var length = BinaryPrimitives.ReadInt32BigEndian(file.AsSpan(offset, 4));
                var type   = Encoding.ASCII.GetString(file, offset + 4, 4);
                chunkTypes.Add(type);

                if (type == "IDAT")
                {
                    imageData.Write(file.AsSpan(offset + 8, length));
                }

                offset += length + 12;
            }

            Assert.AreEqual(file.Length, offset);

            return chunkTypes.ToArray();
        }

        #endregion
    }
}
