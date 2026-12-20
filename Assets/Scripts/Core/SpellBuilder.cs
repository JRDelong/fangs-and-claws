using System;
using System.Collections.Generic;
using System.Linq;

namespace PortalMonster.Core
{
    public class SpellTagGroup
    {
        public string DisplayName { get; set; } = string.Empty;
        public List<string> Tags { get; set; } = new();
    }

    public class SpellTagDefinition
    {
        public string TagId { get; set; } = string.Empty;
        public string CategoryId { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
    }

    public class SpellDefinition
    {
        public string SpellId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public List<string> TagIds { get; set; } = new();
    }

    public class SpellCreationResult
    {
        public SpellDefinition? Spell { get; set; }
        public List<string> Errors { get; set; } = new();
        public List<string> Guidance { get; set; } = new();
        public bool Success => Spell != null && Errors.Count == 0;
    }

    public sealed class SpellBuilderEngine
    {
        private readonly Dictionary<string, SpellTagDefinition> _tags;

        public SpellBuilderEngine(IReadOnlyDictionary<string, SpellTagGroup> groups)
        {
            _tags = new Dictionary<string, SpellTagDefinition>(StringComparer.OrdinalIgnoreCase);
            foreach (var group in groups)
            {
                foreach (string tagName in group.Value.Tags)
                {
                    var tag = new SpellTagDefinition
                    {
                        TagId = $"{ToIdPart(group.Key)}.{ToIdPart(tagName)}",
                        CategoryId = ToIdPart(group.Key),
                        CategoryName = group.Value.DisplayName,
                        DisplayName = tagName
                    };
                    _tags[tag.TagId] = tag;
                }
            }
        }

        public IReadOnlyCollection<SpellTagDefinition> GetAvailableTags() => _tags.Values;

        public SpellCreationResult BuildSpell(
            string name,
            IEnumerable<string> selectedTagIds,
            string description = "")
        {
            var result = new SpellCreationResult();
            if (string.IsNullOrWhiteSpace(name))
                result.Errors.Add("Spell name is required.");

            var selected = selectedTagIds.ToList();
            if (selected.Count == 0)
                result.Errors.Add("Choose at least one spell tag.");

            var unique = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var resolved = new List<SpellTagDefinition>();
            foreach (string tagId in selected)
            {
                if (!unique.Add(tagId))
                {
                    result.Errors.Add($"Spell tag '{tagId}' is selected more than once.");
                    continue;
                }

                if (!_tags.TryGetValue(tagId, out SpellTagDefinition? tag))
                {
                    result.Errors.Add($"Unknown spell tag '{tagId}'.");
                    continue;
                }
                resolved.Add(tag);
            }

            if (!resolved.Any(tag => tag.CategoryId == "effect"))
                result.Guidance.Add("Most spells should include an Effect tag.");
            if (!resolved.Any(tag => tag.CategoryId == "target"))
                result.Guidance.Add("Most spells should include a Target tag.");

            if (result.Errors.Count == 0)
            {
                result.Spell = new SpellDefinition
                {
                    SpellId = Guid.NewGuid().ToString("N"),
                    Name = name.Trim(),
                    Description = description.Trim(),
                    TagIds = resolved.Select(tag => tag.TagId).ToList()
                };
            }

            return result;
        }

        private static string ToIdPart(string value) => new string(
            value.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
    }
}
