using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.Assemblies;

namespace BH.Shared.Utils
{
    public static class ReflectionUtils
    {
        // CurrentAssemblies, not AppDomain.CurrentDomain.GetAssemblies(): the latter can hand back
        // assemblies Unity has already unloaded (UAC0005), and touching one of those is a crash
        // rather than an empty result. TypeCache is the other answer the analyzer offers and is not
        // usable here - it is UnityEditor-only, and this runs in a build.
        public static readonly Type[] AllTypes = CurrentAssemblies
            .GetLoadedAssemblies().SelectMany(a => a.GetTypes()).ToArray();

        public static IEnumerable<Type> GetImplementations<T>() => GetImplementations(typeof(T));
        public static IEnumerable<Type> GetImplementations(Type type) => GetImplementations(new[] { type });

        public static IEnumerable<Type> GetImplementations(IReadOnlyList<Type> toImplement)
        {
            return AllTypes.Where(FilterImpl).Except(toImplement);
            bool FilterImpl(Type type) => !type.IsAbstract && toImplement.Any(i => i.IsAssignableFrom(type));
        }

        public static IEnumerable<T> GetUniqueInstances<T>()
        {
            var implementations = GetImplementations<T>();
            return GetUniqueInstances<T>(implementations);
        }

        public static IEnumerable<T> GetUniqueInstances<T>(IEnumerable<Type> implementations)
        {
            var objects = implementations.Select(Activator.CreateInstance);
            var instances = objects.Select(o => (T)o);
            return instances;
        }
    }
}