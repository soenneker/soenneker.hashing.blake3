using Soenneker.Hashing.Blake3.Constants;
using Soenneker.Hashing.Blake3.ChunkState;
using Soenneker.Hashing.Blake3.Compress;
using Soenneker.Hashing.Blake3.Parent;
using Soenneker.Hashing.Blake3.Simd;
using System;
using System.Buffers;
using System.Diagnostics.Contracts;
using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics.Arm;
using System.Runtime.Intrinsics.X86;
using System.Threading.Tasks;

namespace Soenneker.Hashing.Blake3;

/// <summary>
/// Public API for BLAKE3 hashing. Delegates to compress, chunk state, output, parent, and SIMD modules.
/// </summary>
public static partial class Blake3Hasher
{
    private const int _parallelInputThreshold = 4096;
    private const int _chunksPerWorker = 128;
    private const int _parallelMinChunks = 2 * _chunksPerWorker;

    /// <summary>
    /// Computes the BLAKE3 hash of the input and returns a 32-byte digest.
    /// </summary>
    /// <param name="input">The data to hash.</param>
    /// <returns>A 32-byte array containing the BLAKE3 hash.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="input"/> is <c>null</c>.</exception>
    [Pure]
    public static byte[] Hash(byte[] input)
    {
        if (input is null)
            throw new ArgumentNullException(nameof(input));

        var output = new byte[Blake3Constants.OutLen];
        Hash(input, output);
        return output;
    }

    /// <summary>
    /// Computes the BLAKE3 hash of the input and returns a 32-byte digest.
    /// </summary>
    /// <param name="input">The data to hash.</param>
    /// <returns>A 32-byte array containing the BLAKE3 hash.</returns>
    [Pure]
    public static byte[] Hash(ReadOnlySpan<byte> input)
    {
        var output = new byte[Blake3Constants.OutLen];
        Hash(input, output);
        return output;
    }

    /// <summary>
    /// Computes the BLAKE3 hash of the input and returns a 32-byte digest.
    /// </summary>
    /// <param name="input">The data to hash.</param>
    /// <returns>A 32-byte array containing the BLAKE3 hash.</returns>
    public static byte[] Hash(ReadOnlyMemory<byte> input)
    {
        var output = new byte[Blake3Constants.OutLen];
        Hash(input, output);
        return output;
    }

    /// <summary>
    /// Computes the BLAKE3 hash of the input and writes the 32-byte digest to <paramref name="destination"/>.
    /// </summary>
    /// <param name="input">The data to hash.</param>
    /// <param name="destination">The span to write the 32-byte digest into. Must be at least 32 bytes.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="input"/> is <c>null</c>.</exception>
    public static void Hash(byte[] input, Span<byte> destination)
    {
        if (input is null)
            throw new ArgumentNullException(nameof(input));

        if (input.Length >= Blake3Constants.ChunkLen * _parallelMinChunks)
        {
            HashParallel(input, destination);
            return;
        }

        Hash((ReadOnlySpan<byte>)input, destination);
    }

    /// <summary>
    /// Computes the BLAKE3 hash of the input and writes the 32-byte digest to <paramref name="destination"/>.
    /// </summary>
    /// <param name="input">The data to hash.</param>
    /// <param name="destination">The span to write the 32-byte digest into. Must be at least 32 bytes.</param>
    /// <exception cref="ArgumentException">Thrown when <paramref name="destination"/> has length less than 32.</exception>
    public static void Hash(ReadOnlySpan<byte> input, Span<byte> destination)
    {
        if (destination.Length < Blake3Constants.OutLen)
            throw new ArgumentException($"Destination must be at least {Blake3Constants.OutLen} bytes.", nameof(destination));

        if (input.Length <= Blake3Constants.ChunkLen)
        {
            Blake3ChunkState.ChunkRoot32(input, 0, 0, destination);
            return;
        }

        HashSimdSequential(input, destination);
    }

    /// <summary>
    /// Computes the BLAKE3 hash of the input and writes the 32-byte digest to <paramref name="destination"/>.
    /// </summary>
    /// <param name="input">The data to hash.</param>
    /// <param name="destination">The span to write the 32-byte digest into. Must be at least 32 bytes.</param>
    /// <exception cref="ArgumentException">Thrown when <paramref name="destination"/> has length less than 32.</exception>
    [Pure]
    public static void Hash(ReadOnlyMemory<byte> input, Span<byte> destination)
    {
        if (destination.Length < Blake3Constants.OutLen)
            throw new ArgumentException($"Destination must be at least {Blake3Constants.OutLen} bytes.", nameof(destination));

        if (input.Length >= Blake3Constants.ChunkLen * _parallelMinChunks)
        {
            HashParallel(input, destination);
            return;
        }

        Hash(input.Span, destination);
    }

    /// <summary>
    /// Computes the BLAKE3 hash of the input directly for small inputs and via a temporary copy for parallel hashing of large inputs.
    /// </summary>
    /// <param name="input">The data to hash.</param>
    /// <returns>A 32-byte array containing the BLAKE3 hash.</returns>
    [Pure]
    public static byte[] HashParallelCopy(ReadOnlySpan<byte> input)
    {
        if (input.Length < Blake3Constants.ChunkLen * _parallelMinChunks || Environment.ProcessorCount == 1)
            return Hash(input);

        byte[] copy = ArrayPool<byte>.Shared.Rent(input.Length);
        try
        {
            input.CopyTo(copy);
            return HashParallel(copy.AsMemory(0, input.Length));
        }
        finally
        {
            System.Security.Cryptography.CryptographicOperations.ZeroMemory(copy.AsSpan(0, input.Length));
            ArrayPool<byte>.Shared.Return(copy);
        }
    }

    /// <summary>
    /// Computes the BLAKE3 hash of the string encoded as UTF-8 and returns a 32-byte digest.
    /// </summary>
    /// <param name="s">The string to hash (encoded as UTF-8).</param>
    /// <returns>A 32-byte array containing the BLAKE3 hash.</returns>
    [Pure]
    public static byte[] Hash(string s) => Hash((ReadOnlySpan<char>)s);

    /// <summary>
    /// Hashes the input string (UTF-8) and returns the hash as a lowercase hex string.
    /// </summary>
    /// <param name="input">The string to hash (encoded as UTF-8).</param>
    /// <returns>A 64-character lowercase hex string of the 32-byte BLAKE3 digest.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="input"/> is <c>null</c>.</exception>
    [Pure]
    public static string HashToString(string input)
    {
        if (input is null)
            throw new ArgumentNullException(nameof(input));

        Span<byte> hash = stackalloc byte[Blake3Constants.OutLen];
        HashChars(input.AsSpan(), hash);
        return Convert.ToHexStringLower(hash);
    }

    /// <summary>
    /// Computes the BLAKE3 hash of the character span encoded as UTF-8 and returns a 32-byte digest.
    /// </summary>
    /// <param name="chars">The characters to hash (encoded as UTF-8).</param>
    /// <returns>A 32-byte array containing the BLAKE3 hash.</returns>
    [Pure]
    public static byte[] Hash(ReadOnlySpan<char> chars)
    {
        var output = new byte[Blake3Constants.OutLen];
        HashChars(chars, output);
        return output;
    }

    private static void HashChars(ReadOnlySpan<char> chars, Span<byte> output)
    {
        int maxBytes = chars.Length <= _parallelInputThreshold / 3
            ? chars.Length * 3
            : System.Text.Encoding.UTF8.GetByteCount(chars);

        if (maxBytes <= _parallelInputThreshold)
        {
            Span<byte> buf = stackalloc byte[maxBytes];
            int n = System.Text.Encoding.UTF8.GetBytes(chars, buf);
            Hash(buf[..n], output);
            return;
        }

        byte[] rented = ArrayPool<byte>.Shared.Rent(maxBytes);
        try
        {
            int n = System.Text.Encoding.UTF8.GetBytes(chars, rented);
            Hash(rented.AsMemory(0, n), output);
            return;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rented);
        }
    }

    /// <summary>
    /// Computes the BLAKE3 hash of the input using parallel processing when the input is large enough.
    /// </summary>
    /// <param name="input">The data to hash.</param>
    /// <returns>A 32-byte array containing the BLAKE3 hash.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="input"/> is <c>null</c>.</exception>
    [Pure]
    public static byte[] HashParallel(byte[] input)
    {
        if (input is null)
            throw new ArgumentNullException(nameof(input));

        var output = new byte[Blake3Constants.OutLen];
        HashParallel((ReadOnlyMemory<byte>)input, output);
        return output;
    }

    /// <summary>
    /// Computes the BLAKE3 hash of the input using parallel processing when the input is large enough.
    /// </summary>
    /// <param name="input">The data to hash.</param>
    /// <returns>A 32-byte array containing the BLAKE3 hash.</returns>
    [Pure]
    public static byte[] HashParallel(ReadOnlyMemory<byte> input)
    {
        var output = new byte[Blake3Constants.OutLen];
        HashParallel(input, output);
        return output;
    }

    /// <summary>
    /// Computes the BLAKE3 hash of the input using parallel processing and writes the 32-byte digest to <paramref name="destination"/>.
    /// </summary>
    /// <param name="input">The data to hash.</param>
    /// <param name="destination">The span to write the 32-byte digest into. Must be at least 32 bytes.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="input"/> is <c>null</c>.</exception>
    public static void HashParallel(byte[] input, Span<byte> destination)
    {
        if (input is null)
            throw new ArgumentNullException(nameof(input));

        HashParallel((ReadOnlyMemory<byte>)input, destination);
    }

    /// <summary>
    /// Computes the BLAKE3 hash of the input using parallel processing and writes the 32-byte digest to <paramref name="destination"/>.
    /// </summary>
    /// <param name="input">The data to hash.</param>
    /// <param name="destination">The span to write the 32-byte digest into. Must be at least 32 bytes.</param>
    /// <exception cref="ArgumentException">Thrown when <paramref name="destination"/> has length less than 32.</exception>
    public static void HashParallel(ReadOnlyMemory<byte> input, Span<byte> destination)
    {
        if (destination.Length < Blake3Constants.OutLen)
            throw new ArgumentException($"Destination must be at least {Blake3Constants.OutLen} bytes.", nameof(destination));

        ReadOnlySpan<byte> span = input.Span;
        int chunkCount = GetChunkCount(span.Length);
        if (chunkCount < _parallelMinChunks || Environment.ProcessorCount == 1)
        {
            HashSimdSequential(span, destination);
            return;
        }

        uint[] rented = ArrayPool<uint>.Shared.Rent(chunkCount * 8);
        bool avx2 = Avx2.IsSupported;
        bool neon = !avx2 && AdvSimd.IsSupported;
        int fullChunkCount = span.Length / Blake3Constants.ChunkLen;

        try
        {
            int workers = Math.Min(Environment.ProcessorCount, chunkCount / _chunksPerWorker);
            int perWorker = (chunkCount + workers - 1) / workers;
            Parallel.For(0, workers, w =>
            {
                int start = w * perWorker;
                int end = Math.Min(chunkCount, start + perWorker);
                if (start >= end)
                    return;

                ReadOnlySpan<byte> local = input.Span;
                int i = start;

                if (avx2)
                {
                    for (; i + 8 <= end; i += 8)
                    {
                        if (i + 8 <= fullChunkCount)
                        {
                            Blake3Avx2.ChunkToCvBatch(local, i, rented.AsSpan(i * 8, 64));
                            continue;
                        }

                        for (var k = 0; k < 8; k++)
                        {
                            int chunk = i + k;
                            Blake3ChunkState.ChunkToCv(Blake3ChunkState.GetChunkSlice(local, chunk), (ulong)chunk, 0, rented.AsSpan(chunk * 8, 8));
                        }
                    }
                }
                else if (neon)
                {
                    for (; i + 4 <= end; i += 4)
                    {
                        if (i + 4 <= fullChunkCount)
                        {
                            Blake3Neon.ChunkToCvBatch(local, i, rented.AsSpan(i * 8, 32));
                            continue;
                        }

                        for (var k = 0; k < 4; k++)
                        {
                            int chunk = i + k;
                            Blake3ChunkState.ChunkToCv(Blake3ChunkState.GetChunkSlice(local, chunk), (ulong)chunk, 0, rented.AsSpan(chunk * 8, 8));
                        }
                    }
                }

                for (; i < end; i++)
                    Blake3ChunkState.ChunkToCv(Blake3ChunkState.GetChunkSlice(local, i), (ulong)i, 0, rented.AsSpan(i * 8, 8));
            });

            FinalizeHashFromChunkCvs(rented.AsSpan(0, chunkCount * 8), chunkCount, destination);
        }
        finally
        {
            ArrayPool<uint>.Shared.Return(rented);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static void HashSimdSequential(ReadOnlySpan<byte> input, Span<byte> destination)
    {
        int chunkCount = GetChunkCount(input.Length);
        if (chunkCount == 1)
        {
            Blake3ChunkState.ChunkRoot32(input, 0, 0, destination);
            return;
        }

        Span<uint> cvStack = stackalloc uint[64 * 8];
        var cvStackLen = 0;
        int complete = chunkCount - 1;
        AppendChunks(input, complete, 0, cvStack, ref cvStackLen);
        FinishChunks(input[(complete * Blake3Constants.ChunkLen)..], (ulong)complete, cvStack, cvStackLen, destination);
    }

    private static void AppendChunks(ReadOnlySpan<byte> input, int count, ulong counter, Span<uint> stack, ref int depth)
    {
        Span<uint> batch = stackalloc uint[64];
        Span<uint> parent = stackalloc uint[16];
        int width = Avx2.IsSupported ? 8 : AdvSimd.IsSupported ? 4 : 1;
        while (count > 0)
        {
            int take = count >= width ? width : 1;
            if (take == 8)
                Blake3Avx2.ChunkToCvBatch(input, 0, batch, counter);
            else if (take == 4)
                Blake3Neon.ChunkToCvBatch(input, 0, batch, counter);
            else
                Blake3ChunkState.ChunkToCv(input[..Blake3Constants.ChunkLen], counter, 0, batch[..8]);

            for (int i = 0; i < take; i++)
            {
                Span<uint> cv = batch.Slice(i * 8, 8);
                // Each trailing zero closes one complete subtree.
                for (ulong total = ++counter; (total & 1) == 0; total >>= 1)
                {
                    stack.Slice(--depth * 8, 8).CopyTo(parent);
                    cv.CopyTo(parent[8..]);
                    Blake3Compress.CompressCv(Blake3Constants.Iv, parent, 0, Blake3Constants.BlockLen, Blake3Flags.Parent, cv);
                }

                cv.CopyTo(stack.Slice(depth++ * 8, 8));
            }

            input = input[(take * Blake3Constants.ChunkLen)..];
            count -= take;
        }
    }

    private static void FinishChunks(ReadOnlySpan<byte> last, ulong counter, ReadOnlySpan<uint> stack, int depth, Span<byte> destination)
    {
        Span<uint> current = stackalloc uint[8];
        Span<uint> parent = stackalloc uint[16];
        Blake3ChunkState.ChunkToCv(last, counter, 0, current);
        while (depth > 0)
        {
            stack.Slice(--depth * 8, 8).CopyTo(parent);
            current.CopyTo(parent[8..]);
            if (depth == 0)
            {
                Blake3Compress.CompressRoot32(Blake3Constants.Iv, parent, 0, Blake3Constants.BlockLen, Blake3Flags.Parent | Blake3Flags.Root, destination);
                return;
            }

            Blake3Compress.CompressCv(Blake3Constants.Iv, parent, 0, Blake3Constants.BlockLen, Blake3Flags.Parent, current);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static void HashScalar(ReadOnlySpan<byte> input, Span<byte> destination)
    {
        int chunkCount = GetChunkCount(input.Length);

        if (chunkCount == 1)
        {
            Blake3ChunkState.ChunkRoot32(input, 0, 0, destination);
            return;
        }

        uint[] rented = ArrayPool<uint>.Shared.Rent(chunkCount * 8);
        try
        {
            for (var c = 0; c < chunkCount; c++)
                Blake3ChunkState.ChunkToCv(Blake3ChunkState.GetChunkSlice(input, c), (ulong)c, 0, rented.AsSpan(c * 8, 8));

            FinalizeHashFromChunkCvs(rented.AsSpan(0, chunkCount * 8), chunkCount, destination);
        }
        finally
        {
            ArrayPool<uint>.Shared.Return(rented);
        }
    }

    private static int GetChunkCount(int inputLength)
    {
        return inputLength == 0 ? 1 : 1 + (inputLength - 1) / Blake3Constants.ChunkLen;
    }

    private static void FinalizeHashFromChunkCvs(Span<uint> chunkCvs, int chunkCount, Span<byte> destination)
    {
        int count = chunkCount;

        while (count > 2)
        {
            int pairs = count / 2;

            for (var p = 0; p < pairs; p++)
            {
                int left = p * 2 * 8;
                int right = left + 8;
                int dest = p * 8;
                Blake3Parent.ParentCv(chunkCvs.Slice(left, 8), chunkCvs.Slice(right, 8), Blake3Constants.Iv, 0, chunkCvs.Slice(dest, 8));
            }

            if ((count & 1) == 1)
            {
                int src = (count - 1) * 8;
                int dst = pairs * 8;
                if (src != dst)
                    chunkCvs.Slice(src, 8).CopyTo(chunkCvs.Slice(dst, 8));
                count = pairs + 1;
            }
            else
            {
                count = pairs;
            }
        }

        Blake3Parent.ParentRoot32(chunkCvs.Slice(0, 8), chunkCvs.Slice(8, 8), Blake3Constants.Iv, 0, destination);
    }
}
