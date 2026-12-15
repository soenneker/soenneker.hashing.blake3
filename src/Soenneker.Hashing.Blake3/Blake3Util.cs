using System;
using Soenneker.Hashing.Blake3.Abstract;

namespace Soenneker.Hashing.Blake3;

public sealed class Blake3Util : IBlake3Util
{
    public byte[] Hash(byte[] input) => Blake3Hasher.Hash(input);

    public byte[] Hash(ReadOnlySpan<byte> input) => Blake3Hasher.Hash(input);

    public byte[] Hash(ReadOnlyMemory<byte> input) => Blake3Hasher.Hash(input);

    public void Hash(byte[] input, Span<byte> destination) => Blake3Hasher.Hash(input, destination);

    public void Hash(ReadOnlySpan<byte> input, Span<byte> destination) => Blake3Hasher.Hash(input, destination);

    public void Hash(ReadOnlyMemory<byte> input, Span<byte> destination) => Blake3Hasher.Hash(input, destination);

    public byte[] HashParallelCopy(ReadOnlySpan<byte> input) => Blake3Hasher.HashParallelCopy(input);

    public byte[] Hash(string s) => Blake3Hasher.Hash(s);

    public string HashToString(string input) => Blake3Hasher.HashToString(input);

    public byte[] Hash(ReadOnlySpan<char> chars) => Blake3Hasher.Hash(chars);

    public byte[] HashParallel(byte[] input) => Blake3Hasher.HashParallel(input);

    public byte[] HashParallel(ReadOnlyMemory<byte> input) => Blake3Hasher.HashParallel(input);

    public void HashParallel(byte[] input, Span<byte> destination) => Blake3Hasher.HashParallel(input, destination);

    public void HashParallel(ReadOnlyMemory<byte> input, Span<byte> destination) => Blake3Hasher.HashParallel(input, destination);

    public bool Verify(ReadOnlySpan<byte> input, ReadOnlySpan<byte> expectedHash) => Blake3Hasher.Verify(input, expectedHash);

    public bool Verify(byte[] input, byte[] expectedHash) => Blake3Hasher.Verify(input, expectedHash);

    public bool Verify(string input, ReadOnlySpan<byte> expectedHash) => Blake3Hasher.Verify(input, expectedHash);

    public bool Verify(string input, string expectedHashHex) => Blake3Hasher.Verify(input, expectedHashHex);
}
