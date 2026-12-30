#if NET6_0_OR_GREATER
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FluentAssertions;
using NUnit.Framework;

namespace Vostok.Context.Tests
{
    [TestFixture]
    internal class ContextProperties_SetMany_Tests
    {
        [TestCase(true, false)]
        [TestCase(false, false)]
        [TestCase(true, true)]
        [TestCase(false, true)]
        public void Should_apply_batch_in_order_and_preserve_existing_snapshot(bool overwrite, bool fallback)
        {
            var properties = CreateProperties(fallback);
            properties.Set("key", "old");
            var snapshot = properties.Current;
            ReadOnlySpan<(string, object)> values =
            [
                ("key", "updated"), ("new", 1), ("new", 2),
                ("NEW", null), ("", "empty name")
            ];

            properties.SetMany(values, overwrite).Should().BeTrue();

            properties.Current.Should().BeEquivalentTo(new Dictionary<string, object>
            {
                ["key"] = overwrite ? "updated" : "old",
                ["new"] = overwrite ? 2 : 1,
                ["NEW"] = null,
                [""] = "empty name"
            });
            snapshot.Should().BeEquivalentTo(new Dictionary<string, object> {{"key", "old"}});
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Empty_and_unchanged_batches_should_retain_snapshot(bool fallback)
        {
            var properties = CreateProperties(fallback);
            properties.Set("key", "value");
            properties.Set("null", null);
            var snapshot = properties.Current;
            ReadOnlySpan<(string, object)> unchanged = [("key", "value"), ("null", null)];
            ReadOnlySpan<(string, object)> conflicting = [("key", "different")];

            properties.SetMany(ReadOnlySpan<(string, object)>.Empty).Should().BeFalse();
            properties.SetMany(unchanged).Should().BeFalse();
            properties.SetMany(conflicting, false).Should().BeFalse();

            properties.Current.Should().BeSameAs(snapshot);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Invalid_names_should_be_rejected_before_applying_any_changes(bool fallback)
        {
            var properties = CreateProperties(fallback);
            properties.Set("key", "old");
            var snapshot = properties.Current;
            Action apply = () =>
            {
                ReadOnlySpan<(string, object)> values = [("key", "updated"), (null, 1)];
                properties.SetMany(values);
            };

            apply.Should().Throw<ArgumentException>();

            properties.Current.Should().BeSameAs(snapshot);
            properties.Get<string>("key").Should().Be("old");
        }

        [Test]
        public void Failed_snapshot_preparation_should_not_publish_partial_changes()
        {
            IContextProperties properties = new ContextProperties();
            properties.Set("existing", "original");
            var snapshot = properties.Current;
            Action apply = () => properties.SetMany(new (string, object)[] {("new", 1), ("existing", new ThrowingValue())});

            apply.Should().Throw<InvalidOperationException>();

            properties.Current.Should().BeSameAs(snapshot);
            properties.Current.Should().BeEquivalentTo(new Dictionary<string, object> {{"existing", "original"}});
            properties.SetMany(new (string, object)[] {("other", 2)});
            properties.Current.ContainsKey("new").Should().BeFalse();
            snapshot.ContainsKey("other").Should().BeFalse();
        }

        [Test]
        public void Caller_buffer_changes_should_not_change_published_properties()
        {
            IContextProperties properties = new ContextProperties();
            Span<(string, object)> values = [("first", "value"), ("second", 2)];

            properties.SetMany(values);
            values.Clear();

            properties.Current.Should().BeEquivalentTo(new Dictionary<string, object> {{"first", "value"}, {"second", 2}});
        }

        [Test]
        public async Task Async_branches_should_inherit_batch_and_isolate_further_changes()
        {
            IContextProperties properties = new ContextProperties();
            properties.SetMany(new (string, object)[] {("key", "parent")});
            var parent = properties.Current;
            var resume = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            async Task Branch(string name)
            {
                properties.Get<string>("key").Should().Be("parent");
                properties.SetMany(new (string, object)[] {(name, name), ("key", name)});
                var snapshot = properties.Current;
                await resume.Task;
                properties.Get<string>("key").Should().Be(name);
                properties.SetMany(new (string, object)[] {("key", name + " updated"), ("later", name)});
                snapshot["key"].Should().Be(name);
                snapshot.ContainsKey("later").Should().BeFalse();
                properties.Current.ContainsKey(name == "first" ? "second" : "first").Should().BeFalse();
            }

            // Both branches publish before their first await. Their updates must stay local
            // even while the parent starts the sibling branch and later resumes both of them.
            var first = Branch("first");
            var second = Branch("second");
            var afterBothStarted = properties.Current;
            resume.SetResult(true);
            await Task.WhenAll(first, second);

            afterBothStarted.Should().BeSameAs(parent);
            properties.Current.Should().BeSameAs(parent);
            parent.Should().BeEquivalentTo(new Dictionary<string, object> {{"key", "parent"}});
        }

        [Test]
        public async Task Child_changes_without_a_prior_snapshot_should_not_affect_parent()
        {
            IContextProperties properties = new ContextProperties();
            properties.SetMany(new (string, object)[] {("parent", "value")});

            await Task.Run(async () =>
            {
                await Task.Yield();
                properties.SetMany(new (string, object)[] {("child1", 1), ("child2", 2)});
                await Task.Yield();
                properties.Current.Count.Should().Be(3);
            });

            properties.Current.Should().BeEquivalentTo(new Dictionary<string, object> {{"parent", "value"}});
        }

        private static IContextProperties CreateProperties(bool fallback)
            => fallback ? new DelegatingProperties() : new ContextProperties();

        private class DelegatingProperties : IContextProperties
        {
            private readonly IContextProperties inner = new ContextProperties();
            public IReadOnlyDictionary<string, object> Current => inner.Current;
            public bool Set(string name, object value, bool allowOverwrite = true) => inner.Set(name, value, allowOverwrite);
            public void Remove(string name) => inner.Remove(name);
            public void Clear() => inner.Clear();
        }

        private class ThrowingValue
        {
            public override bool Equals(object obj) => throw new InvalidOperationException("Value comparison failed.");
            public override int GetHashCode() => 0;
        }
    }
}
#endif
