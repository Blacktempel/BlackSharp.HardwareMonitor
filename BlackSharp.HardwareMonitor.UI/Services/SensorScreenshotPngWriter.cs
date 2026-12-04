// SPDX-License-Identifier: MPL-2.0

using System.Buffers.Binary;
using System.IO.Compression;

namespace BlackSharp.HardwareMonitor.UI.Services
{
    /// <summary>
    /// Writes opaque screenshot rows to a single RGB PNG stream.
    /// </summary>
    internal sealed class SensorScreenshotPngWriter : IDisposable
    {
        #region Constructor

        /// <summary>
        /// Writes the PNG signature and header and initializes the scanline compressor.
        /// </summary>
        /// <param name="destination">The writable stream that receives PNG chunks.</param>
        /// <param name="width">The image width in pixels.</param>
        /// <param name="height">The image height in pixels.</param>
        /// <exception cref="ArgumentNullException"><paramref name="destination"/> is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="destination"/> does not support writing.</exception>
        /// <exception cref="ArgumentOutOfRangeException">Either image dimension is less than one.</exception>
        /// <exception cref="OverflowException">The scanline lengths exceed <see cref="int.MaxValue"/>.</exception>
        public SensorScreenshotPngWriter(Stream destination, int width, int height)
        {
            ArgumentNullException.ThrowIfNull(destination);

            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

            if (!destination.CanWrite)
            {
                throw new ArgumentException("The PNG destination must be writable.", nameof(destination));
            }

            _destination     = destination;
            _height          = height;
            _sourceRowLength = checked(width * SourcePixelSize);
            _scanline        = new byte[checked(1 + width * OutputPixelSize)];

            _scanline[0] = SubFilter;

            destination.Write(s_signature);

            Span<byte> header = stackalloc byte[13];
            header.Clear();

            BinaryPrimitives.WriteInt32BigEndian(header, width);
            BinaryPrimitives.WriteInt32BigEndian(header[4..], height);

            header[8] = 8;
            header[9] = TruecolorType;

            WriteChunk(destination, "IHDR"u8, header);

            _imageData = new ImageDataStream(destination);
            _compressor = new ZLibStream(_imageData, CompressionLevel.Fastest, leaveOpen: true);
        }

        #endregion

        #region Fields

        /// <summary>
        /// Specifies the size of a source RGBA or BGRA pixel in bytes.
        /// </summary>
        private const int SourcePixelSize = 4;

        /// <summary>
        /// Specifies the size of an opaque RGB pixel in bytes.
        /// </summary>
        private const int OutputPixelSize = 3;

        /// <summary>
        /// Identifies truecolor RGB data in the PNG header.
        /// </summary>
        private const byte TruecolorType = 2;

        /// <summary>
        /// Identifies the PNG scanline filter that subtracts the preceding pixel.
        /// </summary>
        private const byte SubFilter = 1;

        /// <summary>
        /// Contains the PNG file signature.
        /// </summary>
        private static readonly byte[] s_signature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

        /// <summary>
        /// Contains the lookup table for PNG chunk CRC-32 calculations.
        /// </summary>
        private static readonly uint[] s_crcTable = CreateCrcTable();

        /// <summary>
        /// Holds the destination for the PNG datastream.
        /// </summary>
        private readonly Stream _destination;

        /// <summary>
        /// Holds the stream that frames compressed bytes as PNG image-data chunks.
        /// </summary>
        private readonly ImageDataStream _imageData;

        /// <summary>
        /// Holds the compressor for the image's filtered scanlines.
        /// </summary>
        private readonly ZLibStream _compressor;

        /// <summary>
        /// Holds the filter byte and filtered RGB bytes for one scanline.
        /// </summary>
        private readonly byte[] _scanline;

        /// <summary>
        /// Holds the image height in pixels.
        /// </summary>
        private readonly int _height;

        /// <summary>
        /// Holds the byte count of source pixels in a row, excluding stride padding.
        /// </summary>
        private readonly int _sourceRowLength;

        /// <summary>
        /// Counts rows submitted to the compressor.
        /// </summary>
        private int _rowsWritten;

        /// <summary>
        /// Indicates that the final PNG chunk was written.
        /// </summary>
        private bool _completed;

        /// <summary>
        /// Indicates that the compressor has been released.
        /// </summary>
        private bool _disposed;

        #endregion

        #region Public

        /// <summary>
        /// Filters and compresses consecutive rows of 32-bit pixels.
        /// </summary>
        /// <param name="pixels">The source pixels, ordered from top to bottom.</param>
        /// <param name="stride">The byte distance between consecutive source rows.</param>
        /// <param name="rowCount">The number of source rows.</param>
        /// <param name="sourceIsBgra"><see langword="true"/> for BGRA; <see langword="false"/> for RGBA.</param>
        /// <exception cref="ArgumentOutOfRangeException">The row count or stride is incompatible with the remaining image rows or row length.</exception>
        /// <exception cref="ArgumentException"><paramref name="pixels"/> is shorter than the requested source rows.</exception>
        /// <exception cref="InvalidOperationException">The PNG has already been completed.</exception>
        /// <exception cref="ObjectDisposedException">The writer has been disposed.</exception>
        public void WriteRows(ReadOnlySpan<byte> pixels, int stride, int rowCount, bool sourceIsBgra)
        {
            CheckActive();

            ArgumentOutOfRangeException.ThrowIfNegative(rowCount);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(rowCount, _height - _rowsWritten);
            ArgumentOutOfRangeException.ThrowIfLessThan(stride, _sourceRowLength);

            if (rowCount == 0)
            {
                return;
            }

            var requiredLength = (long)(rowCount - 1) * stride + _sourceRowLength;

            if (pixels.Length < requiredLength)
            {
                throw new ArgumentException("The pixel buffer is shorter than the specified rows.", nameof(pixels));
            }

            var redIndex = sourceIsBgra ? 2 : 0;
            var blueIndex = sourceIsBgra ? 0 : 2;

            // Filter each source row and submit its scanline to the same zlib stream.
            for (int row = 0; row < rowCount; ++row)
            {
                var source = pixels.Slice(row * stride, _sourceRowLength);
                FilterScanline(source, redIndex, blueIndex);

                _compressor.Write(_scanline);
                ++_rowsWritten;
            }
        }

        /// <summary>
        /// Finalizes image compression and writes the PNG end chunk.
        /// </summary>
        /// <exception cref="InvalidOperationException">The PNG is complete or its declared rows have not all been written.</exception>
        /// <exception cref="ObjectDisposedException">The writer has been disposed.</exception>
        public void Complete()
        {
            CheckActive();

            if (_rowsWritten != _height)
            {
                throw new InvalidOperationException("The PNG does not contain all declared rows.");
            }

            _compressor.Dispose();
            _imageData.WritePendingChunk();

            WriteChunk(_destination, "IEND"u8, ReadOnlySpan<byte>.Empty);
            _completed = true;
        }

        /// <summary>
        /// Releases the compressor and leaves the destination stream open.
        /// </summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            if (!_completed)
            {
                _imageData.DiscardWrites();
                _compressor.Dispose();
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Checks that the writer can accept further content.
        /// </summary>
        /// <exception cref="InvalidOperationException">The PNG has already been completed.</exception>
        /// <exception cref="ObjectDisposedException">The writer has been disposed.</exception>
        private void CheckActive()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            if (_completed)
            {
                throw new InvalidOperationException("The PNG has already been completed.");
            }
        }

        /// <summary>
        /// Writes a scanline in RGB order with the PNG Sub filter.
        /// </summary>
        /// <param name="source">One row of 32-bit source pixels.</param>
        /// <param name="redIndex">The red byte offset in a source pixel.</param>
        /// <param name="blueIndex">The blue byte offset in a source pixel.</param>
        private void FilterScanline(ReadOnlySpan<byte> source, int redIndex, int blueIndex)
        {
            int output = 1;

            byte previousRed   = 0;
            byte previousGreen = 0;
            byte previousBlue  = 0;

            // Convert each pixel to RGB and subtract the preceding pixel's matching channels.
            for (int input = 0; input < source.Length; input += SourcePixelSize)
            {
                byte red   = source[input + redIndex];
                byte green = source[input + 1];
                byte blue  = source[input + blueIndex];

                _scanline[output++] = unchecked((byte)(red   - previousRed  ));
                _scanline[output++] = unchecked((byte)(green - previousGreen));
                _scanline[output++] = unchecked((byte)(blue  - previousBlue ));

                previousRed   = red;
                previousGreen = green;
                previousBlue  = blue;
            }
        }

        /// <summary>
        /// Computes the PNG CRC-32 table from the reflected polynomial.
        /// </summary>
        /// <returns>The table indexed by the low byte of the current CRC.</returns>
        private static uint[] CreateCrcTable()
        {
            const uint Polynomial = 0xEDB88320;
            var table = new uint[256];

            // Compute the remainder for each possible CRC table index.
            for (int index = 0; index < table.Length; ++index)
            {
                uint remainder = (uint)index;

                // Shift out each bit and apply the polynomial for a low bit of one.
                for (int bit = 0; bit < 8; ++bit)
                {
                    remainder = (remainder >> 1) ^ ((remainder & 1) == 0 ? 0u : Polynomial);
                }

                table[index] = remainder;
            }

            return table;
        }

        /// <summary>
        /// Folds bytes into an in-progress PNG chunk checksum.
        /// </summary>
        /// <param name="checksum">The current CRC state.</param>
        /// <param name="bytes">The chunk bytes to include.</param>
        /// <returns>The updated CRC state.</returns>
        private static uint UpdateCrc(uint checksum, ReadOnlySpan<byte> bytes)
        {
            // Fold each byte into the CRC state using the reflected lookup table.
            foreach (byte value in bytes)
            {
                checksum = s_crcTable[(checksum ^ value) & 0xFF] ^ (checksum >> 8);
            }

            return checksum;
        }

        /// <summary>
        /// Writes a PNG chunk with its length, type, contents and CRC.
        /// </summary>
        /// <param name="destination">The PNG output stream.</param>
        /// <param name="type">The four-byte chunk type.</param>
        /// <param name="data">The contents of the chunk.</param>
        private static void WriteChunk(Stream destination, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
        {
            Span<byte> number = stackalloc byte[4];

            BinaryPrimitives.WriteInt32BigEndian(number, data.Length);

            destination.Write(number);
            destination.Write(type);

            if (!data.IsEmpty)
            {
                destination.Write(data);
            }

            var checksum = ~UpdateCrc(UpdateCrc(uint.MaxValue, type), data);

            BinaryPrimitives.WriteUInt32BigEndian(number, checksum);
            destination.Write(number);
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Frames compressed PNG image data as consecutive IDAT chunks.
        /// </summary>
        private sealed class ImageDataStream : Stream
        {
            #region Constructor

            /// <summary>
            /// Initializes the stream that writes PNG image-data chunks.
            /// </summary>
            /// <param name="destination">The PNG output stream.</param>
            public ImageDataStream(Stream destination)
            {
                _destination = destination;
            }

            #endregion

            #region Fields

            /// <summary>
            /// Limits the payload in each image-data chunk to 64 KiB.
            /// </summary>
            private const int MaximumChunkDataLength = 64 * 1024;

            /// <summary>
            /// Holds the destination for complete image-data chunks.
            /// </summary>
            private readonly Stream _destination;

            /// <summary>
            /// Holds compressed bytes for the next image-data chunk.
            /// </summary>
            private readonly byte[] _chunk = new byte[MaximumChunkDataLength];

            /// <summary>
            /// Counts compressed bytes in the current chunk payload.
            /// </summary>
            private int _chunkLength;

            /// <summary>
            /// Indicates that compressed bytes are discarded when the writer is disposed early.
            /// </summary>
            private bool _discardWrites;

            #endregion

            #region Properties

            /// <inheritdoc/>
            public override bool CanRead => false;

            /// <inheritdoc/>
            public override bool CanSeek => false;

            /// <inheritdoc/>
            public override bool CanWrite => true;

            /// <inheritdoc/>
            public override long Length => throw new NotSupportedException();

            /// <inheritdoc/>
            public override long Position
            {
                get => throw new NotSupportedException();
                set => throw new NotSupportedException();
            }

            #endregion

            #region Public

            /// <summary>
            /// Discards subsequent writes from the compressor.
            /// </summary>
            public void DiscardWrites()
            {
                _discardWrites = true;
                _chunkLength = 0;
            }

            /// <summary>
            /// Writes the accumulated payload as one image-data chunk.
            /// </summary>
            public void WritePendingChunk()
            {
                if (_chunkLength > 0)
                {
                    WriteChunk(_destination, "IDAT"u8, _chunk.AsSpan(0, _chunkLength));
                    _chunkLength = 0;
                }
            }

            /// <inheritdoc/>
            public override void Flush()
            {
                if (!_discardWrites)
                {
                    WritePendingChunk();
                    _destination.Flush();
                }
            }

            /// <inheritdoc/>
            public override int Read(byte[] buffer, int offset, int count)
            {
                throw new NotSupportedException();
            }

            /// <inheritdoc/>
            public override long Seek(long offset, SeekOrigin origin)
            {
                throw new NotSupportedException();
            }

            /// <inheritdoc/>
            public override void SetLength(long value)
            {
                throw new NotSupportedException();
            }

            /// <inheritdoc/>
            public override void Write(byte[] buffer, int offset, int count)
            {
                Write(buffer.AsSpan(offset, count));
            }

            /// <inheritdoc/>
            public override void Write(ReadOnlySpan<byte> buffer)
            {
                if (_discardWrites)
                {
                    return;
                }

                // Fill each chunk with compressed bytes and write it when it reaches capacity.
                while (!buffer.IsEmpty)
                {
                    var copyLength = Math.Min(buffer.Length, MaximumChunkDataLength - _chunkLength);
                    buffer[..copyLength].CopyTo(_chunk.AsSpan(_chunkLength));

                    _chunkLength += copyLength;
                    buffer = buffer[copyLength..];

                    if (_chunkLength == MaximumChunkDataLength)
                    {
                        WritePendingChunk();
                    }
                }
            }

            #endregion
        }

        #endregion
    }
}
