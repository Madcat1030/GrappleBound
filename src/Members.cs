using System;
using System.Reflection;

namespace GrappleBound
{
    internal static class Members
    {
        private const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic |
            BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

        internal static FieldInfo Field(Type type, string name) =>
            type.GetField(name, Flags) ?? throw new MissingFieldException(type.FullName, name);

        internal static MethodInfo Method(Type type, string name) =>
            type.GetMethod(name, Flags) ?? throw new MissingMethodException(type.FullName, name);
    }
}
