using System;
using System.Collections.Generic;
using System.Linq;

namespace PGRDesktop.Shortcuts
{
    /// <summary>
    /// Ordered set of shortcut definitions keyed by their stable id. Callers always receive copies
    /// so unsaved UI edits cannot corrupt the in-memory catalog.
    /// </summary>
    public sealed class ShortcutCatalog
    {
        private readonly List<string> order = new List<string>();
        private readonly Dictionary<string, ShortcutDefinition> entries =
            new Dictionary<string, ShortcutDefinition>(StringComparer.Ordinal);

        private readonly List<ShortcutDefinition> defaults = new List<ShortcutDefinition>();

        public ShortcutCatalog(IEnumerable<ShortcutDefinition> defaults)
        {
            if (defaults == null)
            {
                throw new ArgumentNullException(nameof(defaults));
            }

            foreach (var definition in defaults)
            {
                if (definition == null)
                {
                    throw new ArgumentException("Default shortcuts must not contain null entries.", nameof(defaults));
                }

                this.defaults.Add(definition.Clone());
            }

            ResetToDefaults();
        }

        /// <summary>All entries in visual order as copies.</summary>
        public IReadOnlyList<ShortcutDefinition> GetAll()
        {
            return order.Select(id => entries[id].Clone()).ToList();
        }

        /// <summary>Returns a copy, or throws when the id is unknown.</summary>
        public ShortcutDefinition GetById(string id)
        {
            if (id == null || !entries.TryGetValue(id, out var definition))
            {
                throw new KeyNotFoundException($"Unknown shortcut id: {id}");
            }

            return definition.Clone();
        }

        public bool Contains(string id)
        {
            return id != null && entries.ContainsKey(id);
        }

        public int Count => entries.Count;

        /// <summary>Adds a new entry or replaces the entry with the same id; order is preserved.</summary>
        public void Upsert(ShortcutDefinition value)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            if (string.IsNullOrWhiteSpace(value.Id))
            {
                throw new ArgumentException("A shortcut id is required.", nameof(value));
            }

            if (!entries.ContainsKey(value.Id))
            {
                order.Add(value.Id);
            }

            entries[value.Id] = value.Clone();
        }

        public void ResetToDefaults()
        {
            order.Clear();
            entries.Clear();
            foreach (var definition in defaults)
            {
                order.Add(definition.Id);
                entries[definition.Id] = definition.Clone();
            }
        }
    }
}
