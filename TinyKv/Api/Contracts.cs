namespace TinyKv;

// What a client can ask the store to do.

public abstract record Command;

public sealed record Put(string Key, string Value) : Command;
public sealed record Get(string Key) : Command;

// What a client gets back.

public abstract record Result;

/// <summary>The Put took effect.</summary>
public sealed record Ok : Result;

/// <summary>The Get found the key.</summary>
public sealed record Found(string Value) : Result;

/// <summary>The Get did not find the key.</summary>
public sealed record NotFound : Result;

/// <summary>
/// Something went wrong. For a Put this is ambiguous: the write may or may not have taken effect.
/// For a Get, nothing was observed.
/// </summary>
public sealed record Error : Result;
