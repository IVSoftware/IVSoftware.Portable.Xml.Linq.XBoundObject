using System;

namespace IVSoftware.Portable.Xml.Linq
{
    /// <summary>
    /// Keeps a reusable enum's values out of DualKeyLookup without removing their XML bindings.
    /// </summary>
    [AttributeUsage(AttributeTargets.Enum, AllowMultiple = false, Inherited = false)]
    public sealed class DualKeyLookupIgnoreAttribute : Attribute { }
}