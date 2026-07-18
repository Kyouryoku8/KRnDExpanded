using System;
using System.Collections.Generic;
using System.Reflection;

namespace KRnD
{
    internal sealed class ModuleSlot
    {
        public int Index;
        public PartModule Module;
    }

    internal static class StockReflection
    {
        private const BindingFlags PublicInstance = BindingFlags.Instance | BindingFlags.Public;

        public static List<ModuleSlot> GetModules(Part part, IEnumerable<string> moduleNames)
        {
            var result = new List<ModuleSlot>();
            if (part == null || part.Modules == null) return result;
            var accepted = new HashSet<string>(moduleNames, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < part.Modules.Count; i++)
            {
                PartModule module = part.Modules[i];
                if (module != null && accepted.Contains(module.moduleName)) result.Add(new ModuleSlot { Index = i, Module = module });
            }
            return result;
        }

        public static object GetMember(object target, string name)
        {
            if (target == null || String.IsNullOrEmpty(name)) return null;
            Type type = target.GetType();
            FieldInfo field = type.GetField(name, PublicInstance);
            if (field != null) return field.GetValue(target);
            PropertyInfo property = type.GetProperty(name, PublicInstance);
            if (property != null && property.CanRead) return property.GetValue(target, null);
            return null;
        }

        public static bool TryGetNumber(object target, string name, out double value)
        {
            value = 0d;
            object raw = GetMember(target, name);
            if (raw == null || raw is Boolean || raw is Enum) return false;
            try
            {
                value = Convert.ToDouble(raw);
                return !Double.IsNaN(value) && !Double.IsInfinity(value);
            }
            catch
            {
                return false;
            }
        }

        public static bool TrySetNumber(object target, string name, double value)
        {
            if (target == null || Double.IsNaN(value) || Double.IsInfinity(value)) return false;
            Type type = target.GetType();
            FieldInfo field = type.GetField(name, PublicInstance);
            if (field != null)
            {
                try
                {
                    field.SetValue(target, Convert.ChangeType(value, field.FieldType));
                    return true;
                }
                catch { return false; }
            }
            PropertyInfo property = type.GetProperty(name, PublicInstance);
            if (property != null && property.CanWrite)
            {
                try
                {
                    property.SetValue(target, Convert.ChangeType(value, property.PropertyType), null);
                    return true;
                }
                catch { return false; }
            }
            return false;
        }

        public static bool TryGetPrimaryField(PartModule module, out string value)
        {
            value = null;
            if (module == null) return false;
            MethodInfo method = module.GetType().GetMethod("GetPrimaryField", PublicInstance, null, Type.EmptyTypes, null);
            if (method == null || method.ReturnType != typeof(string)) return false;
            try
            {
                value = method.Invoke(module, null) as string;
                return value != null;
            }
            catch
            {
                return false;
            }
        }

    }
}
