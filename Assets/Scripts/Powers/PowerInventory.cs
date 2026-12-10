using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The villain's inventory: the items / augments he carries. Every item is one of his powers.
/// Put PowerItem assets in the list in the Inspector; order = priority when two share a motion
/// (with different motions, the motion finished last wins).
/// </summary>
public class PowerInventory : MonoBehaviour
{
    [SerializeField] private List<PowerItem> _items = new List<PowerItem>();

    public IReadOnlyList<PowerItem> Items => _items;

    public void Add(PowerItem item)
    {
        if (item != null && !_items.Contains(item)) _items.Add(item);
    }

    public bool Remove(PowerItem item) => _items.Remove(item);
}
