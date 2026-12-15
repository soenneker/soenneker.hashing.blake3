using Soenneker.Hashing.Blake3.ChunkState;
using Soenneker.Hashing.Blake3.Constants;
using System;
using System.Buffers;
namespace Soenneker.Hashing.Blake3;
public static partial class Blake3Hasher
{
    /// <summary>Incrementally computes a BLAKE3 digest without retaining the complete input.</summary>
    public sealed class Incremental : IDisposable
    {
        private byte[] _chunk = ArrayPool<byte>.Shared.Rent(Blake3Constants.ChunkLen);
        private uint[] _cvStack = ArrayPool<uint>.Shared.Rent(64 * 8);
        private int _chunkLength;
        private int _cvStackLength;
        private ulong _completedChunks;
        private bool _finalized;
        private bool _disposed;
        /// <summary>
        /// Finalizes hash for the incremental.
        /// </summary>
        /// <param name="input">input to read or transform.</param>
        public void Append(ReadOnlySpan<byte> input)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_finalized)
                throw new InvalidOperationException("The hash has already been finalized.");

            if (input.IsEmpty)
                return;

            if (_chunkLength != 0)
            {
                int take = Math.Min(Blake3Constants.ChunkLen - _chunkLength, input.Length);
                input[..take].CopyTo(_chunk.AsSpan(_chunkLength));
                _chunkLength += take;
                input = input[take..];
                if (input.IsEmpty)
                    return;

                AppendChunks(_chunk, 1, _completedChunks, _cvStack, ref _cvStackLength);
                _completedChunks++;
            }

            // The final chunk may need the root flag, even when it is exactly full.
            if (input.Length > Blake3Constants.ChunkLen)
            {
                int count = (input.Length - 1) / Blake3Constants.ChunkLen;
                AppendChunks(input, count, _completedChunks, _cvStack, ref _cvStackLength);
                _completedChunks += (ulong)count;
                input = input[(count * Blake3Constants.ChunkLen)..];
            }

            input.CopyTo(_chunk);
            _chunkLength = input.Length;
        }

        /// <summary>
        /// Finalizes hash for the Incremental.
        /// </summary>
        /// <returns>The resulting byte[].</returns>
        public byte[] FinalizeHash()
        {
            var result = new byte[Blake3Constants.OutLen];
            FinalizeHash(result);
            return result;
        }

        /// <summary>
        /// Finalizes hash for the Incremental.
        /// </summary>
        /// <param name="destination">destination that receives the result.</param>
        public void FinalizeHash(Span<byte> destination)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_finalized)
                throw new InvalidOperationException("The hash has already been finalized.");
            if (destination.Length < Blake3Constants.OutLen)
                throw new ArgumentException($"Destination must be at least {Blake3Constants.OutLen} bytes.", nameof(destination));

            _finalized = true;

            if (_completedChunks == 0)
            {
                Blake3ChunkState.ChunkRoot32(_chunk.AsSpan(0, _chunkLength), 0, 0, destination);
                return;
            }

            FinishChunks(_chunk.AsSpan(0, _chunkLength), _completedChunks, _cvStack, _cvStackLength, destination);
        }

        /// <summary>Discards the current digest state and reuses the buffers for a new hash.</summary>
        public void Reset()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _chunkLength = 0;
            _cvStackLength = 0;
            _completedChunks = 0;
            _finalized = false;
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            ArrayPool<byte>.Shared.Return(_chunk);
            ArrayPool<uint>.Shared.Return(_cvStack);
            _chunk = [];
            _cvStack = [];
            _disposed = true;
        }
    }
}
