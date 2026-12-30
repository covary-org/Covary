namespace Covary.Typesetting.Reading;

/// <summary>
/// What a part of a formula is for, which decides the space beside it. TeX calls such a part an atom, and has these
/// eight classes (The TeXbook, page 158). In a = b + c, = is a relation and + is binary.
/// </summary>
internal enum AtomClass
{
    /// <summary>A letter or a digit, or anything in braces.</summary>
    Ordinary,

    /// <summary>A large sign such as a sum, or a function such as sin.</summary>
    Operator,

    Binary,
    Relation,
    Opening,
    Closing,
    Punctuation,

    /// <summary>What stands between \left and \right, and dots.</summary>
    Inner,
}
