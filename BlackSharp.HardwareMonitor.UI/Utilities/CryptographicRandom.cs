// SPDX-License-Identifier: MPL-2.0

using System.Buffers.Binary;
using System.Security.Cryptography;

namespace BlackSharp.HardwareMonitor.UI.Utilities
{
    /// <summary>
    /// Supplies uniformly distributed values from the system's cryptographic generator.
    /// </summary>
    internal static class CryptographicRandom
    {
        #region Constants

        /// <summary>
        /// Converts a uniformly distributed 53-bit integer into the interval [0, 1).
        /// </summary>
        private const double DoubleUnit = 1.0 / 9007199254740992.0;

        #endregion

        #region Internal

        /// <summary>
        /// Returns a uniformly distributed value between zero and one.
        /// </summary>
        internal static double NextDouble()
        {
            Span<byte> bytes = stackalloc byte[sizeof(ulong)];

            RandomNumberGenerator.Fill(bytes);

            return (BinaryPrimitives.ReadUInt64LittleEndian(bytes) >> 11) * DoubleUnit;
        }

        /// <summary>
        /// Returns either boolean value with equal probability.
        /// </summary>
        internal static bool NextBoolean()
        {
            Span<byte> bytes = stackalloc byte[1];

            RandomNumberGenerator.Fill(bytes);

            return (bytes[0] & 1) != 0;
        }

        #endregion
    }
}
