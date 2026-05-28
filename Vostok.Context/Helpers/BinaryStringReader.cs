using System;
using System.Text;

namespace Vostok.Context.Helpers
{
    internal class BinaryStringReader
    {
        private readonly byte[] buffer;
        private int position;

        public BinaryStringReader(byte[] buffer, int position = 0)
        {
            this.buffer = buffer;
            this.position = position;
        }

        public bool HasDataLeft => position < buffer.Length;

        public string Read()
        {
            if (position > buffer.Length - sizeof(int))
                throw new InvalidOperationException($"Buffer ended unexpectedly while reading string length at position {position}.");

            var size = BitConverter.ToInt32(buffer, position);

            if (size < 0)
                throw new InvalidOperationException($"Read negative string size {size} at position {position}.");

            if (size > buffer.Length - position - sizeof(int))
                throw new InvalidOperationException($"Read string size {size} exceeds remaining buffer at position {position}.");

            var result = Encoding.UTF8.GetString(buffer, position + sizeof(int), size);

            position += sizeof(int) + size;

            return result;
        }
    }
}
