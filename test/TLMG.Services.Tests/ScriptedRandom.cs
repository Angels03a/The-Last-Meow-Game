using System;
using System.Collections.Generic;

namespace TLMG.Services.Tests
{
    internal sealed class ScriptedRandom
    {
        private const int FirstIndex = 0;
        private const int EmptyQueueCount = 0;
        private readonly Queue<int> _indexes = new Queue<int>();

        internal int CallCount { get; private set; }
        internal int? UncheckedNextIndex { get; set; }

        internal void Enqueue(int index)
        {
            _indexes.Enqueue(index);
        }

        internal int PickIndex(int count)
        {
            CallCount++;
            int index = FirstIndex;

            if (UncheckedNextIndex.HasValue)
            {
                index = UncheckedNextIndex.Value;
                UncheckedNextIndex = null;
            }
            else
            {
                if (_indexes.Count > EmptyQueueCount)
                {
                    index = _indexes.Dequeue();
                }

                if (index < FirstIndex || index >= count)
                {
                    throw new ArgumentOutOfRangeException(nameof(count), "El índice indicado no cabe en el rango.");
                }
            }

            return index;
        }
    }
}