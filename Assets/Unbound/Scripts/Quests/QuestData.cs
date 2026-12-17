using System;
using System.Collections.Generic;
using UnityEngine;
using Unbound.Corner4;

namespace Unbound.Quests
{
    public enum QuestCategory
    {
        MainStory = 0,
        Exploration = 1,
        Bounty = 2,
        Gathering = 3,
        Delivery = 4,
        Mystery = 5
    }

    public enum QuestDifficulty
    {
        Easy = 0,
        Normal = 1,
        Hard = 2,
        Epic = 3
    }

    public enum QuestObjectiveType
    {
        DiscoverPOI = 0,
        CollectItem = 1,
        DefeatTarget = 2,
        Interact = 3,
        ReachElevation = 4
    }

    [Serializable]
    public sealed class QuestObjective
    {
        public string Description = "Explore the landmark";
        public QuestObjectiveType Type = QuestObjectiveType.DiscoverPOI;
        public string TargetTag = "Outpost";
        [Min(1)] public int RequiredCount = 1;
    }

    /// <summary>
    /// ScriptableObject defining a world quest linked to UNBOUND biomes and POI tags.
    /// </summary>
    [CreateAssetMenu(fileName = "NewQuestData", menuName = "Unbound/Quest Data")]
    public sealed class QuestData : ScriptableObject
    {
        [Header("Identity")]
        public string QuestId = "quest_001";
        public string Title = "Frontier Recon";
        [TextArea(2, 4)] public string Description = "Scout the frontier outpost and report back.";
        public QuestCategory Category = QuestCategory.Exploration;
        public QuestDifficulty Difficulty = QuestDifficulty.Normal;
        [Range(1, 50)] public int RecommendedLevel = 1;

        [Header("World Binding")]
        public BiomeType PreferredBiome = BiomeType.Plains;
        public string[] TargetPOITags = { "Outpost" };

        [Header("Objectives")]
        public List<QuestObjective> Objectives = new();

        [Header("Rewards")]
        [Min(0)] public int RewardXP = 250;
        [Min(0)] public int RewardGold = 100;
        public string RewardItemName = "Wayfarer's Compass";
    }
}
