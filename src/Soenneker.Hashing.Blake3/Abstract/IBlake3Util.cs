using System;

namespace Soenneker.Hashing.Blake3.Abstract;

/// <summary>Computes and verifies BLAKE3 digests of in-memory data.</summary>
public interface IBlake3Util
{
    /// <summary>Returns the 32-byte BLAKE3 digest of the input.</summary>
    byte[] Hash(byte[] input);

    /// <summary>Returns the 32-byte BLAKE3 digest of the input.</summary>
    byte[] Hash(ReadOnlySpan<byte> input);

    /// <summary>Returns the 32-byte BLAKE3 digest of the input.</summary>
    byte[] Hash(ReadOnlyMemory<byte> input);

    /// <summary>Writes the 32-byte BLAKE3 digest into the supplied destination.</summary>
    void Hash(byte[] input, Span<byte> destination);

    /// <summary>Writes the 32-byte BLAKE3 digest into the supplied destination.</summary>
    void Hash(ReadOnlySpan<byte> input, Span<byte> destination);

    /// <summary>Writes the 32-byte BLAKE3 digest into the supplied destination.</summary>
    void Hash(ReadOnlyMemory<byte> input, Span<byte> destination);

    /// <summary>Copies the input for parallel hashing and returns its 32-byte digest.</summary>
    byte[] HashParallelCopy(ReadOnlySpan<byte> input);

    /// <summary>Returns the 32-byte BLAKE3 digest of the UTF-8 encoded text.</summary>
    byte[] Hash(string s);

    /// <summary>Returns the BLAKE3 digest of the UTF-8 encoded text as lowercase hexadecimal.</summary>
    string HashToString(string input);

    /// <summary>Returns the 32-byte BLAKE3 digest of the UTF-8 encoded text.</summary>
    byte[] Hash(ReadOnlySpan<char> chars);

    /// <summary>Returns the 32-byte BLAKE3 digest of the input. Uses parallel hashing for large inputs.</summary>
    byte[] HashParallel(byte[] input);

    /// <summary>Returns the 32-byte BLAKE3 digest of the input. Uses parallel hashing for large inputs.</summary>
    byte[] HashParallel(ReadOnlyMemory<byte> input);

    /// <summary>Writes the 32-byte BLAKE3 digest into the supplied destination. Uses parallel hashing for large inputs.</summary>
    void HashParallel(byte[] input, Span<byte> destination);

    /// <summary>Writes the 32-byte BLAKE3 digest into the supplied destination. Uses parallel hashing for large inputs.</summary>
    void HashParallel(ReadOnlyMemory<byte> input, Span<byte> destination);

    /// <summary>Compares the computed digest with the expected 32-byte digest using a constant-time digest comparison.</summary>
    bool Verify(ReadOnlySpan<byte> input, ReadOnlySpan<byte> expectedHash);

    /// <summary>Compares the computed digest with the expected 32-byte digest using a constant-time digest comparison.</summary>
    bool Verify(byte[] input, byte[] expectedHash);

    /// <summary>Compares the computed digest with the expected 32-byte digest using a constant-time digest comparison.</summary>
    bool Verify(string input, ReadOnlySpan<byte> expectedHash);

    /// <summary>Compares the computed digest with the expected hexadecimal digest using a constant-time digest comparison.</summary>
    bool Verify(string input, string expectedHashHex);
}
