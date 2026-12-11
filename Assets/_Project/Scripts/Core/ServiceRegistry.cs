using System;
using System.Collections.Generic;

namespace MindGame.Core
{
    public static class ServiceRegistry
    {
        private static readonly Dictionary<Type, object> Services = new Dictionary<Type, object>();

        public static void Register<T>(T service) where T : class
        {
            if (service == null)
            {
                throw new ArgumentNullException(nameof(service));
            }

            Services[typeof(T)] = service;
        }

        public static void Unregister<T>(T service) where T : class
        {
            Type key = typeof(T);
            if (Services.TryGetValue(key, out object current) && ReferenceEquals(current, service))
            {
                Services.Remove(key);
            }
        }

        public static T Get<T>() where T : class
        {
            if (Services.TryGetValue(typeof(T), out object service))
            {
                return (T)service;
            }

            throw new InvalidOperationException($"Service {typeof(T).Name} is not registered.");
        }

        public static bool TryGet<T>(out T service) where T : class
        {
            if (Services.TryGetValue(typeof(T), out object raw) && raw is T typed)
            {
                service = typed;
                return true;
            }

            service = null;
            return false;
        }

        public static void ClearAll()
        {
            Services.Clear();
        }
    }
}
