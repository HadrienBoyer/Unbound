using System;
using System.Collections.Generic;

namespace Unbound.Common
{
    /// <summary>
    /// Allocation-free doubly linked list backed by a node pool for O(1) insertion,
    /// removal, and LRU chunk tracking.
    /// </summary>
    public sealed class EffectiveLinkedList<T>
    {
        public sealed class Node
        {
            public T Value;
            public Node Prev;
            public Node Next;
            internal EffectiveLinkedList<T> Owner;
        }

        private readonly Stack<Node> _nodePool = new(32);

        public Node First { get; private set; }
        public Node Last { get; private set; }
        public int Count { get; private set; }

        public Node AddFirst(T value)
        {
            Node node = RentNode(value);
            if (First == null)
            {
                First = Last = node;
            }
            else
            {
                node.Next = First;
                First.Prev = node;
                First = node;
            }
            Count++;
            return node;
        }

        public Node AddLast(T value)
        {
            Node node = RentNode(value);
            if (Last == null)
            {
                First = Last = node;
            }
            else
            {
                node.Prev = Last;
                Last.Next = node;
                Last = node;
            }
            Count++;
            return node;
        }

        public void MoveToFirst(Node node)
        {
            if (node == null || node.Owner != this || node == First) return;
            Unlink(node);
            node.Prev = null;
            node.Next = First;
            if (First != null) First.Prev = node;
            First = node;
            if (Last == null) Last = node;
        }

        public void Remove(Node node)
        {
            if (node == null || node.Owner != this) return;
            Unlink(node);
            Count--;
            ReturnNode(node);
        }

        public void Clear()
        {
            Node current = First;
            while (current != null)
            {
                Node next = current.Next;
                ReturnNode(current);
                current = next;
            }
            First = null;
            Last = null;
            Count = 0;
        }

        private void Unlink(Node node)
        {
            if (node.Prev != null) node.Prev.Next = node.Next;
            else First = node.Next;

            if (node.Next != null) node.Next.Prev = node.Prev;
            else Last = node.Prev;

            node.Prev = null;
            node.Next = null;
        }

        private Node RentNode(T value)
        {
            Node node = _nodePool.Count > 0 ? _nodePool.Pop() : new Node();
            node.Value = value;
            node.Owner = this;
            node.Prev = null;
            node.Next = null;
            return node;
        }

        private void ReturnNode(Node node)
        {
            node.Value = default;
            node.Owner = null;
            node.Prev = null;
            node.Next = null;
            _nodePool.Push(node);
        }
    }
}
