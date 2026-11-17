using System;

namespace Landlord.Core.Events
{
    public enum LedgerKind
    {
        KnockRent,
        KnockStash,
        BuyProperty,
        BuyTier,
        BuyAutomation,
        HireStaff,
        BuyHand,
    }

    /// <summary>One cash movement the player should understand (02 §7).</summary>
    public readonly struct LedgerEntry
    {
        public LedgerEntry(double clock, LedgerKind kind, string detail, double amount, double tax = 0)
        {
            Clock = clock;
            Kind = kind;
            Detail = detail ?? "";
            Amount = amount;
            Tax = tax;
        }

        public double Clock { get; }
        public LedgerKind Kind { get; }
        public string Detail { get; }
        /// <summary>Net cash change (positive = income).</summary>
        public double Amount { get; }
        public double Tax { get; }
    }

    /// <summary>
    /// Ring buffer of the last <see cref="Capacity"/> operations (02 §7). Not saved: session UX only.
    /// </summary>
    public sealed class OperationLedger
    {
        public const int Capacity = 50;

        private readonly LedgerEntry[] _buf = new LedgerEntry[Capacity];
        private int _count;
        private int _next;

        public int Count => _count;

        public void Record(double clock, LedgerKind kind, string detail, double amount, double tax = 0)
        {
            _buf[_next] = new LedgerEntry(clock, kind, detail, amount, tax);
            _next = (_next + 1) % Capacity;
            if (_count < Capacity) _count++;
        }

        /// <summary>Newest first.</summary>
        public LedgerEntry this[int newestIndex]
        {
            get
            {
                if (newestIndex < 0 || newestIndex >= _count) throw new ArgumentOutOfRangeException(nameof(newestIndex));
                var i = _next - 1 - newestIndex;
                if (i < 0) i += Capacity;
                return _buf[i];
            }
        }

        public void Clear()
        {
            _count = 0;
            _next = 0;
        }
    }
}
