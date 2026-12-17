using IVSoftware.Portable.Common.Exceptions;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Xml.Linq;

namespace IVSoftware.Portable.Xml.Linq
{
    /// <summary>
    /// Exposes read-only mappings from enum identities to XML elements.
    /// </summary>
    public interface IReadOnlyEnumToXElementDictionary : IReadOnlyDictionary<Enum, XElement>
    { }

    /// <summary>
    /// Exposes read-only mappings from XML elements to enum identities.
    /// </summary>
    public interface IReadOnlyXElementToEnumDictionary : IReadOnlyDictionary<XElement, Enum>
    { }

    /// <summary>
    /// Exposes both read-only lookup directions and collection change notifications.
    /// </summary>
    /// <remarks>
    /// Select a named directional interface for ambiguous inherited members and enumeration.
    /// DualKeyLookup exposes live mappings; returned XML elements remain mutable.
    /// </remarks>
    public interface IDualKeyLookup
    : INotifyCollectionChanged
    , IReadOnlyEnumToXElementDictionary
    , IReadOnlyXElementToEnumDictionary
    {
        XElement this[Enum key, bool @throw = false] { get; set; }
        Enum this[XElement key, bool @throw = false] { get; set; }
        Dictionary<Enum, XElement>.KeyCollection EnumKeys { get; }

        event EventHandler<BeforeModifyMappingCancelEventArgs> BeforeModifyMapping;

        void Clear();
    }

    /// <summary>
    /// Provides a bidirectional lookup between Enum values and XElement nodes.
    /// 
    /// The DualKeyLookup class maintains a synchronized mapping between:
    /// - Enums (keys) → XML Elements (values)
    /// - XML Elements (keys) → Enums (values)
    ///
    /// This enables efficient two-way retrieval, allowing elements to be looked up
    /// by their associated Enum identifier and vice versa. It is useful for XML 
    /// structures that require both hierarchical data representation and runtime object binding.
    ///
    /// Features:
    /// - Direct access via indexers for Enum-to-XElement and XElement-to-Enum lookups.
    /// - Automatic synchronization between mappings to prevent inconsistencies.
    /// - Optional exception throwing, both for strict retrieval and to prevent reassignment of existing mappings.
    /// - Provides the <see cref="EnumKeys"/> property to allow external enumeration or management of Enum keys.
    /// </summary>

    [DebuggerDisplay("{Count}")]
    public class DualKeyLookup : IDualKeyLookup
    {
        /// <summary>
        /// Qualifies a mapping before either indexer changes lookup state or raises notifications.
        /// </summary>
        /// <remarks>
        /// Ignored enum types retain their XML identities without claiming lookup entries.
        /// Removal bypasses admission. Overrides can add policy while retaining the base rule.
        /// </remarks>
        protected virtual bool CanAddMapping(Enum id, XElement element)
            => !id.GetType().IsDefined(typeof(DualKeyLookupIgnoreAttribute), false);

        private readonly Dictionary<Enum, XElement> _id2x = new Dictionary<Enum, XElement>();

        /// <summary>
        /// Looks up an element by enum identity and qualifies non-null mapping writes before mutation.
        /// </summary>
        public virtual XElement this[Enum key, bool @throw = false]
        {
            get =>
                @throw
                ? _id2x[key]
                : _id2x.TryGetValue(key, out var xel)
                ? xel
                : null!;
            set
            {
                if (value is not null && !CanAddMapping(key, value)) return;

                if (value is null)
                {
                    if (_id2x.TryGetValue(key, out var xel))
                    {
                        _id2x.Remove(key);
                        if (_x2id.ContainsKey(xel))
                        {
                            _x2id.Remove(xel);
                        }
                        CollectionChanged?.Invoke(
                            this,
                            new NotifyCollectionChangedEventArgs(
                                NotifyCollectionChangedAction.Remove,
                                new KeyValuePair<Enum, XElement>(key, xel)));

                    }
                }
                else
                {
                    if (this[key] is XElement prevXEL)
                    {
                        if (Equals(value, prevXEL))
                        {
                            return;
                        }
                        else
                        {
                            var e = new BeforeModifyMappingCancelEventArgs(key, prevXEL, value);
                            BeforeModifyMapping?.Invoke(this, e);
                            if (e.Cancel) return;

                            if (@throw)
                            {
                                this.ThrowHard<InvalidOperationException>(
                                    "Cannot overwrite existing mapping with a different value when 'throw' is set.");
                                return;
                            }
                            else
                            {
                                // Eradicate the previous pair.
                                this[key] = null!;
                            }
                        }
                    }
                    _id2x[key] = value;
                    _x2id[value] = key;
                    CollectionChanged?.Invoke(
                        this,
                        new NotifyCollectionChangedEventArgs(
                            NotifyCollectionChangedAction.Add,
                            new KeyValuePair<Enum, XElement>(key, value)));

                }
            }
        }
        private readonly Dictionary<XElement, Enum> _x2id = new Dictionary<XElement, Enum>();

        public event NotifyCollectionChangedEventHandler? CollectionChanged;
        public event EventHandler<BeforeModifyMappingCancelEventArgs>? BeforeModifyMapping;

        /// <summary>
        /// Looks up an enum identity by element and qualifies non-null mapping writes before mutation.
        /// </summary>
        public virtual Enum this[XElement key, bool @throw = false]
        {
            get =>
                @throw
                ? _x2id[key]
                : _x2id.TryGetValue(key, out var id)
                ? id
                : null!;
            set
            {
                if (value is not null && !CanAddMapping(value, key)) return;

                if (value is null)
                {
                    if (_x2id.TryGetValue(key, out var id))
                    {
                        _x2id.Remove(key);
                        if (_id2x.ContainsKey(id))
                        {
                            _id2x.Remove(id);
                        }
                        CollectionChanged?.Invoke(
                            this,
                            new NotifyCollectionChangedEventArgs(
                                NotifyCollectionChangedAction.Remove,
                                new KeyValuePair<Enum, XElement>(id, key)));
                    }
                }
                else
                {
                    if (this[key] is Enum prevID)
                    {
                        if (Equals(value, prevID))
                        {
                            return;
                        }
                        else
                        {
                            var e = new BeforeModifyMappingCancelEventArgs(key, prevID, value);
                            BeforeModifyMapping?.Invoke(this, e);
                            if (e.Cancel) return;
                            if (@throw)
                            {
                                this.ThrowHard<InvalidOperationException>(
                                    "Cannot overwrite existing mapping with a different value when 'throw' is set.");
                                return;
                            }
                            else
                            {
                                // Eradicate the previous pair.
                                this[key] = null!;
                            }
                        }
                    }
                    _x2id[key] = value;
                    _id2x[value] = key;
                    CollectionChanged?.Invoke(
                        this,
                        new NotifyCollectionChangedEventArgs(
                            NotifyCollectionChangedAction.Add,
                            new KeyValuePair<Enum, XElement>(value, key)));
                }
            }
        }
        public int Count
        {
            get
            {
                Debug.Assert(_x2id.Count == _id2x.Count);
                return _x2id.Count;
            }
        }

        public void Clear()
        {
            _x2id.Clear();
            _id2x.Clear();
            CollectionChanged?.Invoke(
                this,
                new NotifyCollectionChangedEventArgs(
                NotifyCollectionChangedAction.Reset));
        }
        /// <summary>
        /// Gets a collection of Enum keys currently stored in the lookup.
        /// </summary>
        /// <remarks>
        /// This property enables external enumeration or copying of the Enum-to-XElement mappings.
        /// It can be used to implement custom merge or synchronization logic between multiple
        /// <see cref="DualKeyLookup"/> instances.
        /// </remarks>

        public Dictionary<Enum, XElement>.KeyCollection EnumKeys => _id2x.Keys;

        XElement IReadOnlyDictionary<Enum, XElement>.this[Enum key] => this[key, @throw: true];

        Enum IReadOnlyDictionary<XElement, Enum>.this[XElement key] => this[key, @throw: true];

        IEnumerable<Enum> IReadOnlyDictionary<Enum, XElement>.Keys => _id2x.Keys;

        IEnumerable<XElement> IReadOnlyDictionary<Enum, XElement>.Values => _id2x.Values;

        IEnumerable<XElement> IReadOnlyDictionary<XElement, Enum>.Keys => _x2id.Keys;

        IEnumerable<Enum> IReadOnlyDictionary<XElement, Enum>.Values => _x2id.Values;

        int IReadOnlyCollection<KeyValuePair<Enum, XElement>>.Count => Count;

        int IReadOnlyCollection<KeyValuePair<XElement, Enum>>.Count => Count;

        bool IReadOnlyDictionary<Enum, XElement>.ContainsKey(Enum key) => _id2x.ContainsKey(key);

        bool IReadOnlyDictionary<XElement, Enum>.ContainsKey(XElement key) => _x2id.ContainsKey(key);

        bool IReadOnlyDictionary<Enum, XElement>.TryGetValue(Enum key, out XElement value)
            => _id2x.TryGetValue(key, out value);

        bool IReadOnlyDictionary<XElement, Enum>.TryGetValue(XElement key, out Enum value)
            => _x2id.TryGetValue(key, out value);

        IEnumerator<KeyValuePair<Enum, XElement>> IEnumerable<KeyValuePair<Enum, XElement>>.GetEnumerator()
            => _id2x.GetEnumerator();

        IEnumerator<KeyValuePair<XElement, Enum>> IEnumerable<KeyValuePair<XElement, Enum>>.GetEnumerator()
            => _x2id.GetEnumerator();

        // The shared non-generic contract uses the enum-to-element direction.
        IEnumerator IEnumerable.GetEnumerator() => _id2x.GetEnumerator();
    }
}
