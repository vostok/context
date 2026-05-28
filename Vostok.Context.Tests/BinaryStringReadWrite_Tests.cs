using System;
using FluentAssertions;
using NUnit.Framework;
using Vostok.Context.Helpers;

namespace Vostok.Context.Tests
{
    [TestFixture]
    internal class BinaryStringReadWrite_Tests
    {
        [Test]
        public void Reader_should_correctly_read_strings_written_by_writer()
        {
            var writer = new BinaryStringWriter(1);

            writer.Write("");
            writer.Write("Hello!");
            writer.Write("Привет!");

            var base64 = writer.ToBase64String();

            var reader = new BinaryStringReader(Convert.FromBase64String(base64));

            reader.Read().Should().Be("");
            reader.Read().Should().Be("Hello!");
            reader.Read().Should().Be("Привет!");

            reader.HasDataLeft.Should().BeFalse();
        }

        [Test]
        public void Reader_should_throw_when_buffer_is_too_short_to_contain_length_prefix()
        {
            var reader = new BinaryStringReader(new byte[] {1});

            Action read = () => reader.Read();

            read.Should().Throw<InvalidOperationException>();
        }

        [Test]
        public void Reader_should_throw_when_length_prefix_is_negative()
        {
            var reader = new BinaryStringReader(new byte[] {0xFF, 0xFF, 0xFF, 0xFF});

            Action read = () => reader.Read();

            read.Should().Throw<InvalidOperationException>();
        }

        [Test]
        public void Reader_should_throw_when_length_prefix_exceeds_remaining_buffer()
        {
            var reader = new BinaryStringReader(new byte[] {0xFF, 0xFF, 0xFF, 0x7F});

            Action read = () => reader.Read();

            read.Should().Throw<InvalidOperationException>();
        }

        [Test]
        public void Reader_should_throw_when_length_prefix_is_one_byte_past_buffer_end()
        {
            var reader = new BinaryStringReader(new byte[] {2, 0, 0, 0, 0});

            Action read = () => reader.Read();

            read.Should().Throw<InvalidOperationException>();
        }
    }
}