using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

/// <summary>
/// A finger that was on the glass before a menu opened (a thumb on the stick, a button he was just pressing) presses nothing in
/// it: for Unity it would press whatever comes up under it, like RESTART. It lies like a pane over all menus, but only for
/// those fingers. The others, and the same one once it has landed again, go through.
/// </summary>
public class TouchBlocker : BaseRaycaster
{
    /// <summary>The touch screen's numbers of the fingers that have to land again.</summary>
    public HashSet<int> Fingers { get; } = new HashSet<int>();

    public override Camera eventCamera => null;
    public override int sortOrderPriority => int.MaxValue;
    public override int renderOrderPriority => int.MaxValue;

    public override void Raycast(PointerEventData eventData, List<RaycastResult> results)
    {
        if (!(eventData is ExtendedPointerEventData pointer) || !Fingers.Contains(pointer.touchId)) return;
        results.Add(new RaycastResult { gameObject = gameObject, module = this, index = results.Count, screenPosition = eventData.position, sortingOrder = int.MaxValue });
    }
}
