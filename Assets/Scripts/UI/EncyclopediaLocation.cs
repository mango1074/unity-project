using UnityEngine;

[CreateAssetMenu(menuName = "Adventure/Encyclopedia Location")]
public sealed class EncyclopediaLocation : ScriptableObject
{
    [SerializeField] private string locationId;
    [SerializeField] private string displayName;
    [SerializeField] private Sprite icon;
    [SerializeField, TextArea] private string description;

    public string Id => locationId;
    public string DisplayName => displayName;
    public Sprite Icon => icon;
    public string Description => description;
}
