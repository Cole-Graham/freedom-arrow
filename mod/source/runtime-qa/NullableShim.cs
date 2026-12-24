// The game's interop assemblies hold a NullableAttribute without its constructors, and the compiler takes that one for some LINQ lambdas (CS0656). This one is found first.
namespace System.Runtime.CompilerServices;
[AttributeUsage(AttributeTargets.All)] internal sealed class NullableAttribute : Attribute { public NullableAttribute(byte flag) { } public NullableAttribute(byte[] flags) { } }
