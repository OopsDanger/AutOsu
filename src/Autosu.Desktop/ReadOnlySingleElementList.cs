using System;
using System.Collections;
using System.Collections.Generic;

// Helper the decompiler references from collection expressions: a one-element,
// read-only view that satisfies every collection interface the original code used.
internal sealed class _003C_003Ez__ReadOnlySingleElementList<T> : IEnumerable, ICollection, IList, IEnumerable<T>, IReadOnlyCollection<T>, IReadOnlyList<T>, ICollection<T>, IList<T>
{
    private sealed class Enumerator : IDisposable, IEnumerator, IEnumerator<T>
    {
        private readonly T _item;
        private bool _moveNextCalled;
        object IEnumerator.Current => _item;
        T IEnumerator<T>.Current => _item;
        public Enumerator(T item) { _item = item; }
        bool IEnumerator.MoveNext() => !_moveNextCalled && (_moveNextCalled = true);
        void IEnumerator.Reset() { _moveNextCalled = false; }
        void IDisposable.Dispose() { }
    }

    private readonly T _item;
    public _003C_003Ez__ReadOnlySingleElementList(T item) { _item = item; }

    int ICollection.Count => 1;
    int ICollection<T>.Count => 1;
    int IReadOnlyCollection<T>.Count => 1;
    bool ICollection.IsSynchronized => false;
    object ICollection.SyncRoot => this;
    bool IList.IsFixedSize => true;
    bool IList.IsReadOnly => true;
    bool ICollection<T>.IsReadOnly => true;

    void ICollection.CopyTo(Array array, int index) => array.SetValue(_item, index);
    void ICollection<T>.CopyTo(T[] array, int arrayIndex) => array[arrayIndex] = _item;

    IEnumerator IEnumerable.GetEnumerator() => new Enumerator(_item);
    IEnumerator<T> IEnumerable<T>.GetEnumerator() => new Enumerator(_item);

    bool IList.Contains(object? value) => EqualityComparer<T>.Default.Equals(_item, (T)value!);
    bool ICollection<T>.Contains(T value) => EqualityComparer<T>.Default.Equals(_item, value);
    int IList.IndexOf(object? value) => EqualityComparer<T>.Default.Equals(_item, (T)value!) ? 0 : -1;
    int IList<T>.IndexOf(T value) => EqualityComparer<T>.Default.Equals(_item, value) ? 0 : -1;

    object? IList.this[int index]
    {
        get => index == 0 ? _item : throw new ArgumentOutOfRangeException(nameof(index));
        set => throw new NotSupportedException();
    }

    T IReadOnlyList<T>.this[int index] => index == 0 ? _item : throw new ArgumentOutOfRangeException(nameof(index));

    T IList<T>.this[int index]
    {
        get => index == 0 ? _item : throw new ArgumentOutOfRangeException(nameof(index));
        set => throw new NotSupportedException();
    }

    int IList.Add(object? value) => throw new NotSupportedException();
    void ICollection<T>.Add(T value) => throw new NotSupportedException();
    void IList.Clear() => throw new NotSupportedException();
    void ICollection<T>.Clear() => throw new NotSupportedException();
    void IList.Insert(int index, object? value) => throw new NotSupportedException();
    void IList<T>.Insert(int index, T value) => throw new NotSupportedException();
    void IList.Remove(object? value) => throw new NotSupportedException();
    bool ICollection<T>.Remove(T value) => throw new NotSupportedException();
    void IList.RemoveAt(int index) => throw new NotSupportedException();
    void IList<T>.RemoveAt(int index) => throw new NotSupportedException();
}
