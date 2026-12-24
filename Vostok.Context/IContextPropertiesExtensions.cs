using System;
using System.Collections.Generic;
using JetBrains.Annotations;

namespace Vostok.Context
{
    [PublicAPI]
    public static class IContextPropertiesExtensions
    {
#if NET6_0_OR_GREATER
        /// <summary>
        /// <para>Sets properties in order, using the same overwrite and equality rules as <see cref="IContextProperties.Set"/>.</para>
        /// <para>Duplicate names are processed in order; null values are allowed. All names are validated before applying changes.</para>
        /// <para>The standard implementation synchronously publishes one snapshot after preparing all changes, or none if preparation fails
        /// or all entries are unchanged. Other implementations receive individual Set calls and may retain earlier changes if a later call fails.</para>
        /// <para>The span is consumed synchronously and is not retained. Its backing storage must not be modified during the call.</para>
        /// </summary>
        /// <returns>True if at least one effective change was made; false for an empty batch or when no entry changed a value.</returns>
        public static bool SetMany(
            [NotNull] this IContextProperties properties,
            ReadOnlySpan<(string Name, object Value)> values,
            bool allowOverwrite = true)
        {
            if (properties == null)
                throw new ArgumentNullException(nameof(properties));

            foreach (var (name, _) in values)
                if (name == null)
                    throw new ArgumentException("Property names must not be null.", nameof(values));

            if (properties is ContextProperties contextProperties)
                return contextProperties.SetMany(values, allowOverwrite);

            var changed = false;
            foreach (var (name, value) in values)
                changed |= properties.Set(name, value, allowOverwrite);

            return changed;
        }
#endif

        public static TValue Get<TValue>([NotNull] this IContextProperties properties, [NotNull] string name, [CanBeNull] TValue defaultValue = default)
        {
            if (!properties.Current.TryGetValue(name, out var value))
                return defaultValue;

            if (value is TValue typedValue)
                return typedValue;

            return defaultValue;
        }

        public static TValue Get<TValue>([NotNull] this IContextProperties properties, [NotNull] string name, [NotNull] Func<TValue> getDefaultValue)
        {
            if (!properties.Current.TryGetValue(name, out var value))
                return getDefaultValue();

            if (value is TValue typedValue)
                return typedValue;

            return getDefaultValue();
        }

        public static IDisposable Use([NotNull] this IContextProperties properties, [NotNull] string name, [CanBeNull] object value)
        {
            var oldValueExisted = properties.Current.TryGetValue(name, out var oldValue);

            properties.Set(name, value);

            return new ContextPropertyScope(properties, name, oldValue, oldValueExisted);
        }

        public static IDisposable Use([NotNull] this IContextProperties properties, [NotNull] IReadOnlyDictionary<string, object> values)
        {
            var data = new (string, object, bool)[values.Count];
            var dataIndex = data.Length - 1;

            foreach (var pair in values)
            {
                var oldValueExisted = properties.Current.TryGetValue(pair.Key, out var oldValue);

                data[dataIndex--] = (pair.Key, oldValue, oldValueExisted);

                properties.Set(pair.Key, pair.Value);
            }

            return new ContextPropertiesScope(properties, data);
        }

        private class ContextPropertyScope : IDisposable
        {
            private readonly IContextProperties properties;
            private readonly string key;
            private readonly object oldValue;
            private readonly bool oldValueExisted;

            public ContextPropertyScope(IContextProperties properties, string key, object oldValue, bool oldValueExisted)
            {
                this.properties = properties;
                this.key = key;
                this.oldValue = oldValue;
                this.oldValueExisted = oldValueExisted;
            }

            public void Dispose()
            {
                if (oldValueExisted)
                {
                    properties.Set(key, oldValue);
                }
                else
                {
                    properties.Remove(key);
                }
            }
        }

        private class ContextPropertiesScope : IDisposable
        {
            private readonly IContextProperties properties;
            private readonly (string, object, bool)[] data;

            public ContextPropertiesScope(IContextProperties properties, (string, object, bool)[] data)
            {
                this.properties = properties;
                this.data = data;
            }

            public void Dispose()
            {
                foreach (var (name, oldValue, oldValueExisted) in data)
                {
                    if (oldValueExisted)
                    {
                        properties.Set(name, oldValue);
                    }
                    else
                    {
                        properties.Remove(name);
                    }
                }
            }
        }
    }
}