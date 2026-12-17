using System;
using System.Collections.Generic;
using UnityEngine;
using Unbound.Corner4;

namespace Unbound.Quests
{
    /// <summary>
    /// Registry of QuestData assets with fast queries by biome, category, or POI tag.
    /// </summary>
    [CreateAssetMenu(fileName = "QuestDatabase", menuName = "Unbound/Quest Database")]
    public sealed class QuestDatabase : ScriptableObject
    {
        [SerializeField] private List<QuestData> _quests = new();

        public IReadOnlyList<QuestData> Quests => _quests;

        public void SetQuests(List<QuestData> quests)
        {
            _quests.Clear();
            if (quests != null) _quests.AddRange(quests);
        }

        public void GetByBiome(BiomeType biome, List<QuestData> results)
        {
            results.Clear();
            for (int i = 0; i < _quests.Count; i++)
            {
                QuestData q = _quests[i];
                if (q != null && q.PreferredBiome == biome) results.Add(q);
            }
        }

        public void GetByPOITag(string tag, List<QuestData> results)
        {
            results.Clear();
            if (string.IsNullOrEmpty(tag)) return;

            for (int i = 0; i < _quests.Count; i++)
            {
                QuestData q = _quests[i];
                if (q == null || q.TargetPOITags == null) continue;
                for (int t = 0; t < q.TargetPOITags.Length; t++)
                {
                    if (string.Equals(q.TargetPOITags[t], tag, StringComparison.OrdinalIgnoreCase))
                    {
                        results.Add(q);
                        break;
                    }
                }
            }
        }
    }
}
