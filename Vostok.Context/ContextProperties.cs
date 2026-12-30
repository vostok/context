using System;
using System.Collections.Generic;
using System.Threading;
using Vostok.Commons.Collections;

namespace Vostok.Context
{
    internal class ContextProperties : IContextProperties
    {
        private static readonly ImmutableArrayDictionary<string, object> EmptyProperties
            = new ImmutableArrayDictionary<string, object>(0, StringComparer.Ordinal);

        private readonly AsyncLocal<ImmutableArrayDictionary<string, object>> container;

        public ContextProperties()
        {
            container = new AsyncLocal<ImmutableArrayDictionary<string, object>>();
        }

        public IReadOnlyDictionary<string, object> Current => Properties;

        public bool Set(string name, object value, bool allowOverwrite = true)
        {
            if (name == null)
                throw new ArgumentNullException(nameof(name));

            var propertiesBefore = Properties;
            var propertiesAfter = propertiesBefore.Set(name, value, allowOverwrite);

            if (ReferenceEquals(propertiesBefore, propertiesAfter))
                return false;

            Properties = propertiesAfter;

            return true;
        }

#if NET6_0_OR_GREATER
        internal bool SetMany(ReadOnlySpan<(string Name, object Value)> values, bool allowOverwrite)
        {
            var propertiesBefore = Properties;
            var propertiesAfter = propertiesBefore;

            foreach (var (name, value) in values)
                propertiesAfter = propertiesAfter.Set(name, value, allowOverwrite);

            if (ReferenceEquals(propertiesBefore, propertiesAfter))
                return false;

            Properties = propertiesAfter;
            return true;
        }
#endif

        public void Remove(string name)
        {
            if (name == null)
                throw new ArgumentNullException(nameof(name));

            var propertiesBefore = Properties;
            var propertiesAfter = propertiesBefore.Remove(name);

            if (ReferenceEquals(propertiesBefore, propertiesAfter))
                return;

            Properties = propertiesAfter;
        }

        public void Clear()
        {
            Properties = ImmutableArrayDictionary<string, object>.Empty;
        }

        private ImmutableArrayDictionary<string, object> Properties
        {
            get => container.Value ?? EmptyProperties;
            set => container.Value = value;
        }
    }
}