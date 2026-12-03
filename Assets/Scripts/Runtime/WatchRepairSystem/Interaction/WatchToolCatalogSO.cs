using System;
using System.Collections.Generic;
using UnityEngine;

namespace Horology
{
    [CreateAssetMenu(fileName = "WatchToolCatalog", menuName = "Watch Sim/Watch Tool Catalog")]
    public class WatchToolCatalogSO : ScriptableObject
    {
        [Serializable]
        public struct ToolDefinition
        {
            public WatchToolType ToolType;
            public string DisplayName;
            public string HotkeyLabel;
            [TextArea(2, 3)] public string Description;
            public Color AccentColor;
            public Vector3 HoldEulerOffset;
        }

        [Serializable]
        public struct PartToolRule
        {
            public WatchPartKind Kind;
            public WatchToolType RemoveTool;
            public WatchToolType InstallTool;
        }

        [SerializeField] private List<ToolDefinition> _tools = new List<ToolDefinition>();
        [SerializeField] private List<PartToolRule> _partRules = new List<PartToolRule>();

        public ToolDefinition GetToolDefinition(WatchToolType type)
        {
            for (int i = 0; i < _tools.Count; i++)
            {
                if (_tools[i].ToolType == type) return _tools[i];
            }

            return new ToolDefinition
            {
                ToolType = type,
                DisplayName = WatchTooltipCatalogSO.FormatRawName(type.ToString()),
                HotkeyLabel = ((int)type + 1).ToString(),
                Description = "Watchmaker tool.",
                AccentColor = new Color(0.75f, 0.78f, 0.84f, 1.0f),
                HoldEulerOffset = new Vector3(-35.0f, 15.0f, -25.0f)
            };
        }

        public WatchToolType GetRemoveTool(WatchPartKind kind)
        {
            for (int i = 0; i < _partRules.Count; i++)
            {
                if (_partRules[i].Kind == kind) return _partRules[i].RemoveTool;
            }
            return WatchToolType.Hand;
        }

        public WatchToolType GetInstallTool(WatchPartKind kind)
        {
            for (int i = 0; i < _partRules.Count; i++)
            {
                if (_partRules[i].Kind == kind) return _partRules[i].InstallTool;
            }
            return WatchToolType.Hand;
        }

        public static WatchToolCatalogSO CreateRuntimeDefault()
        {
            WatchToolCatalogSO so = CreateInstance<WatchToolCatalogSO>();
            so.PopulateDefaults();
            return so;
        }

        private void Reset() => PopulateDefaults();

        [ContextMenu("Populate Default Tool Rules")]
        public void PopulateDefaults()
        {
            _tools = new List<ToolDefinition>
            {
                new ToolDefinition
                {
                    ToolType = WatchToolType.Hand,
                    DisplayName = "Bare Hand",
                    HotkeyLabel = "1",
                    Description = "Handles large parts (dial, sector plates, crown) and operates external controls.",
                    AccentColor = new Color(0.85f, 0.85f, 0.88f, 1.0f),
                    HoldEulerOffset = Vector3.zero
                },
                new ToolDefinition
                {
                    ToolType = WatchToolType.Screwdriver,
                    DisplayName = "Precision Screwdriver",
                    HotkeyLabel = "2",
                    Description = "Fastens and unfastens movement screws and threaded hand caps.",
                    AccentColor = new Color(0.82f, 0.24f, 0.22f, 1.0f),
                    HoldEulerOffset = new Vector3(-18.0f, 12.0f, -22.0f)
                },
                new ToolDefinition
                {
                    ToolType = WatchToolType.Tweezers,
                    DisplayName = "Brass Tweezers",
                    HotkeyLabel = "3",
                    Description = "Lifts delicate gears, levers, and escapement parts. Drag debris shards out of the gears.",
                    AccentColor = new Color(0.84f, 0.68f, 0.30f, 1.0f),
                    HoldEulerOffset = new Vector3(-16.0f, 16.0f, -26.0f)
                },
                new ToolDefinition
                {
                    ToolType = WatchToolType.HandPuller,
                    DisplayName = "Hand Puller",
                    HotkeyLabel = "4",
                    Description = "Safely lifts and seats press-fit watch hands on the center arbor.",
                    AccentColor = new Color(0.26f, 0.54f, 0.78f, 1.0f),
                    HoldEulerOffset = new Vector3(-15.0f, 8.0f, -18.0f)
                },
                new ToolDefinition
                {
                    ToolType = WatchToolType.MagnifyingGlass,
                    DisplayName = "Watchmaker Loupe",
                    HotkeyLabel = "5",
                    Description = "Secondary tool. Magnifies internals and reveals condition, speed, and oil while using other tools.",
                    AccentColor = new Color(0.80f, 0.64f, 0.28f, 1.0f),
                    HoldEulerOffset = new Vector3(0.0f, 0.0f, 138.0f)
                },
                new ToolDefinition
                {
                    ToolType = WatchToolType.Oiler,
                    DisplayName = "Precision Oiler",
                    HotkeyLabel = "6",
                    Description = "Applies horological oil to gears, jewels, and escapement parts to reduce friction.",
                    AccentColor = new Color(0.20f, 0.66f, 0.52f, 1.0f),
                    HoldEulerOffset = new Vector3(-18.0f, 14.0f, -24.0f)
                }
            };

            _partRules = new List<PartToolRule>
            {
                new PartToolRule { Kind = WatchPartKind.Dial, RemoveTool = WatchToolType.Hand, InstallTool = WatchToolType.Hand },
                new PartToolRule { Kind = WatchPartKind.SectorPlate, RemoveTool = WatchToolType.Hand, InstallTool = WatchToolType.Hand },
                new PartToolRule { Kind = WatchPartKind.Crown, RemoveTool = WatchToolType.Hand, InstallTool = WatchToolType.Hand },

                new PartToolRule { Kind = WatchPartKind.Screw, RemoveTool = WatchToolType.Screwdriver, InstallTool = WatchToolType.Screwdriver },
                new PartToolRule { Kind = WatchPartKind.HandCap, RemoveTool = WatchToolType.Screwdriver, InstallTool = WatchToolType.Screwdriver },

                new PartToolRule { Kind = WatchPartKind.Hand, RemoveTool = WatchToolType.HandPuller, InstallTool = WatchToolType.HandPuller },
                new PartToolRule { Kind = WatchPartKind.AlarmHand, RemoveTool = WatchToolType.HandPuller, InstallTool = WatchToolType.HandPuller },

                new PartToolRule { Kind = WatchPartKind.Gear, RemoveTool = WatchToolType.Tweezers, InstallTool = WatchToolType.Tweezers },
                new PartToolRule { Kind = WatchPartKind.WindingGear, RemoveTool = WatchToolType.Tweezers, InstallTool = WatchToolType.Tweezers },
                new PartToolRule { Kind = WatchPartKind.SettingGear, RemoveTool = WatchToolType.Tweezers, InstallTool = WatchToolType.Tweezers },
                new PartToolRule { Kind = WatchPartKind.AlarmGear, RemoveTool = WatchToolType.Tweezers, InstallTool = WatchToolType.Tweezers },
                new PartToolRule { Kind = WatchPartKind.PalletFork, RemoveTool = WatchToolType.Tweezers, InstallTool = WatchToolType.Tweezers },
                new PartToolRule { Kind = WatchPartKind.BalanceWheel, RemoveTool = WatchToolType.Tweezers, InstallTool = WatchToolType.Tweezers },
                new PartToolRule { Kind = WatchPartKind.ChronographLever, RemoveTool = WatchToolType.Tweezers, InstallTool = WatchToolType.Tweezers },
                new PartToolRule { Kind = WatchPartKind.AlarmMechanism, RemoveTool = WatchToolType.Tweezers, InstallTool = WatchToolType.Tweezers }
            };
        }
    }
}