using System;
using System.Reflection;
using HarmonyLib;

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

        // Check the whole method before changing any instructions.
        internal static bool MatchExactly(this CodeMatcher code, string patch, int expected, params CodeMatch[] pattern)
        {
            int count = 0;
            while (code.MatchStartForward(pattern).IsValid)
            {
                count++;
                code.Advance(pattern.Length);
            }
            if (count != expected)
            {
                Plugin.Log.LogError($"{patch} skipped. Expected {expected} IL matches, found {count}.");
                return false;
            }
            code.Start().MatchStartForward(pattern);
            return true;
        }
    }
}
