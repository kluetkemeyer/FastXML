using System.Reflection;
using FastXml.Mapping;

namespace FastXml.Generation;

/// <summary>Pairs a shared wire slot with the CLR handles needed only during delegate compilation.</summary>
internal sealed record RuntimeBinding(MemberMapping Mapping, MemberInfo Member, MemberInfo? Flag, Type ValueType);
