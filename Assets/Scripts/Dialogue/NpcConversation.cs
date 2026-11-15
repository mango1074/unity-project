using System;
using UnityEngine;

public enum NpcDialoguePresentation { Standard, LedgerOrder, Counter }

public enum NpcDialogueAction { Continue, Close, OpenManagement, OpenToolUpgrade, OpenBlacksmith, OpenStoreInterior, OpenStoreSupplies }

public enum NpcCounterRole { StoreBuilder, KitchenSmith, Blacksmith }

[Serializable]
public sealed class NpcDialogueChoice
{
    public string label;
    public NpcDialogueAction action;
    public int targetNode = -1;
}

[Serializable]
public sealed class NpcDialogueNode
{
    [TextArea(2, 5)] public string text;
    public int nextNode = -1;
    public NpcDialogueChoice[] choices = Array.Empty<NpcDialogueChoice>();
}

[CreateAssetMenu(menuName = "Dialogue/NPC Conversation")]
public sealed class NpcConversation : ScriptableObject
{
    public NpcDialoguePresentation presentation;
    public NpcCounterRole counterRole;
    public string speakerName;
    public Sprite portrait;
    public NpcDialogueNode[] nodes = Array.Empty<NpcDialogueNode>();

    public bool IsValid()
    {
        if (nodes == null || nodes.Length == 0) return false;
        foreach (var node in nodes)
        {
            if (node == null || node.nextNode < -1 || node.nextNode >= nodes.Length) return false;
            if (node.choices == null) continue;
            if (node.choices.Length > 4) return false;
            foreach (var choice in node.choices)
                if (choice == null || string.IsNullOrWhiteSpace(choice.label) ||
                    choice.targetNode < -1 || choice.targetNode >= nodes.Length ||
                    (choice.action == NpcDialogueAction.Continue && choice.targetNode < 0)) return false;
        }
        return true;
    }
}
