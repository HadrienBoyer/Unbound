using System;
using System.Collections.Generic;
using UnityEngine;
using Unbound.Common;
using Unbound.Corner4;

namespace Unbound.Quests
{
    /// <summary>
    /// Lightweight runtime quest tracker bound to a QuestDatabase for testing
    /// and prototyping UNBOUND worlds with active/completed quest state.
    /// </summary>
    public sealed class QuestTracker : MonoBehaviour
    {
        [SerializeField, Inline] private QuestDatabase _database;
        [SerializeField] private List<QuestData> _activeQuests = new();
        [SerializeField] private List<string> _completedQuestIds = new();

        public event Action<QuestData> OnQuestStarted;
        public event Action<QuestData> OnQuestCompleted;

        public QuestDatabase Database
        {
            get => _database;
            set => _database = value;
        }

        public IReadOnlyList<QuestData> ActiveQuests => _activeQuests;
        public IReadOnlyList<string> CompletedQuestIds => _completedQuestIds;

        private void OnEnable()
        {
            SceneCache.Register(this);
            if (Application.isPlaying && _activeQuests.Count == 0 && _database != null && _database.Quests.Count > 0)
            {
                StartQuest(_database.Quests[0]);
            }
        }

        private void OnDisable() => SceneCache.Unregister(this);

        public bool StartQuest(QuestData quest)
        {
            if (quest == null || _activeQuests.Contains(quest) || _completedQuestIds.Contains(quest.QuestId))
                return false;

            _activeQuests.Add(quest);
            OnQuestStarted?.Invoke(quest);
            return true;
        }

        public bool CompleteQuest(QuestData quest)
        {
            if (quest == null || !_activeQuests.Remove(quest)) return false;

            if (!_completedQuestIds.Contains(quest.QuestId))
            {
                _completedQuestIds.Add(quest.QuestId);
            }
            OnQuestCompleted?.Invoke(quest);
            return true;
        }

        public void GetAvailableQuestsForBiome(BiomeType biome, List<QuestData> results)
        {
            results.Clear();
            if (_database == null) return;

            var all = _database.Quests;
            for (int i = 0; i < all.Count; i++)
            {
                QuestData q = all[i];
                if (q != null && q.PreferredBiome == biome && !_completedQuestIds.Contains(q.QuestId))
                {
                    results.Add(q);
                }
            }
        }
    }
}
