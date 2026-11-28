using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Reflection;

namespace GwyfOdds
{
    /// <summary>Small reflection helper: reads public/private members with a cache.</summary>
    public static class R
    {
        private static readonly ConcurrentDictionary<string, FieldInfo> Fields = new ConcurrentDictionary<string, FieldInfo>();
        private static readonly ConcurrentDictionary<string, PropertyInfo> Props = new ConcurrentDictionary<string, PropertyInfo>();

        private const BindingFlags All =
            BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        public static FieldInfo Field(Type t, string name)
        {
            string key = t.FullName + "|" + name;
            if (Fields.TryGetValue(key, out var fi)) return fi;
            for (var cur = t; cur != null; cur = cur.BaseType)
            {
                fi = cur.GetField(name, All | BindingFlags.DeclaredOnly);
                if (fi != null) break;
            }
            Fields[key] = fi;
            return fi;
        }

        public static PropertyInfo Prop(Type t, string name)
        {
            string key = t.FullName + "|" + name;
            if (Props.TryGetValue(key, out var pi)) return pi;
            for (var cur = t; cur != null; cur = cur.BaseType)
            {
                pi = cur.GetProperty(name, All | BindingFlags.DeclaredOnly);
                if (pi != null) break;
            }
            Props[key] = pi;
            return pi;
        }

        public static object GetStatic(Type t, string name)
        {
            var fi = Field(t, name);
            if (fi != null) { try { return fi.GetValue(null); } catch { return null; } }
            return null;
        }

        public static object Get(object obj, string name)
        {
            if (obj == null) return null;
            var fi = Field(obj.GetType(), name);
            if (fi != null) { try { return fi.GetValue(obj); } catch { return null; } }
            var pi = Prop(obj.GetType(), name);
            if (pi != null && pi.CanRead) { try { return pi.GetValue(obj); } catch { return null; } }
            return null;
        }

        public static float GetFloat(object obj, string name, float fallback = 0f)
        {
            var v = Get(obj, name);
            try { return v == null ? fallback : Convert.ToSingle(v); } catch { return fallback; }
        }

        public static int GetInt(object obj, string name, int fallback = 0)
        {
            var v = Get(obj, name);
            try { return v == null ? fallback : Convert.ToInt32(v); } catch { return fallback; }
        }

        public static bool GetBool(object obj, string name, bool fallback = false)
        {
            var v = Get(obj, name);
            try { return v == null ? fallback : Convert.ToBoolean(v); } catch { return fallback; }
        }

        public static string GetString(object obj, string name, string fallback = null)
        {
            var v = Get(obj, name);
            return v == null ? fallback : v.ToString();
        }

        public static IEnumerable<object> Items(object listLike)
        {
            if (listLike is System.Collections.IEnumerable e)
                foreach (var item in e) yield return item;
        }

        public static int Count(object listLike)
        {
            if (listLike == null) return 0;
            if (listLike is System.Collections.ICollection c) return c.Count;
            int n = 0;
            foreach (var _ in Items(listLike)) n++;
            return n;
        }

        public static object At(object listLike, int index)
        {
            if (listLike is System.Collections.IList l && index >= 0 && index < l.Count) return l[index];
            int i = 0;
            foreach (var item in Items(listLike)) { if (i++ == index) return item; }
            return null;
        }

        public static Type TypeByName(string name)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type[] types;
                try { types = asm.GetTypes(); } catch { continue; }
                foreach (var t in types) if (t.Name == name) return t;
            }
            return null;
        }
    }
}
