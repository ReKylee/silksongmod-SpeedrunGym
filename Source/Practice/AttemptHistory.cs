using System;

namespace SpeedrunGym.Practice;

internal sealed class AttemptHistory {
    internal const int Capacity = 128;
    private readonly Result[] entries = new Result[Capacity];
    private int start;
    internal int Count { get; private set; }

    internal ref readonly Result this[int index] {
        get {
            if ((uint)index >= Count) throw new ArgumentOutOfRangeException(nameof(index));
            return ref entries[(start + index) % Capacity];
        }
    }

    internal void Append(in Result result) {
        entries[(start + Count) % Capacity] = result;
        if (Count < Capacity) Count++;
        else start = (start + 1) % Capacity;
    }

    internal void Clear() {
        Array.Clear(entries, 0, Capacity);
        Count = start = 0;
    }
}
