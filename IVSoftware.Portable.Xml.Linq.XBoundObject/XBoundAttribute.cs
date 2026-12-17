using IVSoftware.Portable.Common.Exceptions;
using IVSoftware.Portable.Disposable;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Xml.Linq;

namespace IVSoftware.Portable.Xml.Linq
{
	public class XBoundAttribute : XAttribute
    {
        /// <summary>
        /// Fully Qualified Base Method
        /// </summary>
        public XBoundAttribute(
            XName name, 
            object tag,
            string? text = null,
            SetOption options = SetOption.NameToLower)
        : base(
              name: getSafeName(name, tag, text, options),
              value: getSafeValue(tag, text, options))
        {
            if (tag == null) throw new ArgumentNullException("tag");
            switch (options)
            {
                case SetOption.None:
                case SetOption.NameToLower:
                    break;
                default:
                    Debug.WriteLine($"Unsupported {nameof(SetOption)}: {options} will be IGNORED." );
                    break;
            }
            Tag = tag;
        }
        private static string getSafeName(
            XName xname,
            object tag,
            string? text = null,
            SetOption options = SetOption.NameToLower)
        {
            var name = xname?.LocalName;
            if (name == null || string.IsNullOrWhiteSpace(name))
            {
                if (tag == null)
                {
                    throw new ArgumentNullException(nameof(tag), "Cannot infer name from null tag.");
                }

                name = tag.GetType().Name.Split('`')[0];
            }

            return options.HasFlag(SetOption.NameToLower)
                ? name.ToLower()
                : name;
        }

        private static string getSafeValue(
           object tag,
           string? text = null,
           SetOption options = SetOption.NameToLower)
        {
            if (tag == null)
            {
                tag.ThrowHard<ArgumentNullException>(nameof(tag));
            }

            if (!string.IsNullOrWhiteSpace(text))
            {
                return options.HasFlag(SetOption.ValueToLower)
                    ? text!.ToLower()
                    : text!;
            }

            // Default fallback: derive from tag
            return getNameForType(tag!);
        }

        internal void RaiseObjectBound()
        {
            using (_dhostObjectBound.GetToken(this))
            {
                try
                {
                    if (_dhostObjectBound.AddVisited(this))
                    {
                        ObjectBound?.Invoke(Parent, new ObjectBoundEventArgs(this));
                    }
                }
                catch (Exception ex)
                {
                    // New contract ∴ soft
                    this.RethrowSoft(ex);
                }
            }
        }

        internal void RaiseBoundObjectChanged()
        {
            using (_dhostBoundObjectChanged.GetToken(sender: this))
            {
                try
                {
                    if (_dhostBoundObjectChanged.AddVisited(this))
                    {
                        BoundObjectChanged?.Invoke(this, new ObjectBoundEventArgs(Tag));
                    }
                }
                catch (Exception ex)
                {
                    // New contract ∴ soft
                    this.RethrowSoft(ex);
                }
            }
        }

        /// <summary>
        /// Copy-Construct from another XBoundAttribute
        /// </summary>
        public XBoundAttribute(XBoundAttribute other)
		: base(other)
		{
			Tag = other.Tag;
		}
		/// <summary>
		/// Initialize standard XAttribute where value
		/// is rendered as value.ToString()
		/// </summary>
		public XBoundAttribute(XName name, object tag)
		: this(name, tag, getNameForType(tag), SetOption.NameToLower)
		{
			if (tag == null) throw new ArgumentNullException("tag");
			Tag = tag;
		}
		/// <summary>
		/// Initialize standard XAttribute where value
		/// is rendered as value.ToString()
		/// </summary>
		public XBoundAttribute(XName name, object tag, string text)
        : this(name, tag, text, SetOption.NameToLower)
        {
			if (tag == null) throw new ArgumentNullException("tag");
			Tag = tag;
        }

        /// <summary>
        /// Retains a non-null runtime object and announces accepted changes separately from binding.
        /// </summary>
        /// <remarks>
        /// - Raises BoundObjectChanged after assignment, including constructor initialization.
        /// - Equal assignments are silent outside an active change notification.
        /// - Null or reentrant assignments are rejected through Common's ThrowHard mechanism.
        /// </remarks>
        public object Tag
        {
            get => _tag;
            set
            {
                if (value is null)
                {
                    this.ThrowHard<InvalidOperationException>("Tag cannot be set to null.");
                }
                else if (_dhostBoundObjectChanged.ContainsVisited(this))
                {
                    this.ThrowHard<InvalidOperationException>("Reentrancy detected.");
                }
                else
                {
                    if (!Equals(_tag, value))
                    {
                        _tag = value;
                        RaiseBoundObjectChanged();
                    }
                }
            }
        }
        object _tag = default!;


		private static string getNameForType(object tag)
		{
			var type = tag.GetType();
            if (type.IsEnum)
            {
                return $"[{tag.GetType().Name}.{tag.ToString()}]";
            }
            else
            {
                return $"[{tag.GetType().Name.Split('`')[0]}]";
            }
        }

        /// <summary>
        /// Reports an attribute bound to its parent element.
        /// </summary>
        /// <remarks>
        /// - Sender is the parent XElement; BoundObject is the XBoundAttribute containing the Tag.
        /// - Binding helpers raise this event after attaching the attribute.
        /// - Subscriber failures are reported through Common's RethrowSoft mechanism.
        /// </remarks>
        public static event ObjectBoundEventHandler? ObjectBound;
        DHostVisited _dhostObjectBound = new();

        /// <summary>
        /// Reports an accepted change to the runtime object held in Tag.
        /// </summary>
        /// <remarks>
        /// - Sender is the XBoundAttribute; BoundObject is the newly accepted Tag.
        /// - Constructor initialization can notify before the attribute has a parent.
        /// - The per-attribute guard rejects nested Tag assignments during this notification.
        /// - Subscriber failures are reported through Common's RethrowSoft mechanism.
        /// </remarks>
        public static event ObjectBoundEventHandler? BoundObjectChanged;
        DHostVisited _dhostBoundObjectChanged = new();
    }

    class DHostVisited : DisposableHost
    {
        protected override void OnFinalDispose(FinalDisposeEventArgs e)
        {
            base.OnFinalDispose(e);
            _visited.Clear();
        }
        readonly HashSet<XBoundAttribute> _visited = new();
        public bool AddVisited(XBoundAttribute xba)
        {
            lock(_lock)
            {
                return _visited.Add(xba);
            }
        }
        public bool ContainsVisited(XBoundAttribute xba)
        {
            lock(_lock)
            {
                return _visited.Contains(xba);
            }
        }
        object _lock = new();
    }

    public delegate void ObjectBoundEventHandler(object sender, ObjectBoundEventArgs e);
    public class ObjectBoundEventArgs : EventArgs
    {
        public ObjectBoundEventArgs(object o) => BoundObject = o;
        public object BoundObject { get; }
    }
}
