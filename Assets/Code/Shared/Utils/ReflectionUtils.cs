using System;
using System.Collections.Generic;
using System.Linq;

namespace BH.Shared.Utils
{
    public class ReflectionUtils
    {
        public static readonly Type[] AllTypes = AppDomain.CurrentDomain
            .GetAssemblies().SelectMany(a => a.GetTypes()).ToArray();
        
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