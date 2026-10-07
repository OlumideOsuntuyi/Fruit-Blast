using System.Collections.Generic;

using UnityEngine;

/// <summary>
/// Reuses board pieces instead of instantiating one per spawned fruit and destroying it on pop,
/// so long cascades do not allocate. <see cref="GameBoard.MakeAt"/> takes pieces from here and
/// every piece hands itself back when its pop, wash or teardown animation ends.
/// <para>
/// A piece whose icon was detached (the bomb's explode-and-collapse) cannot be reused and is
/// destroyed instead. Free pieces wait inactive under a hidden root in the board's scene.
/// </para>
/// </summary>
public static class CellSlotItemPool
{
    static readonly Stack<CellSlotItem> free = new Stack<CellSlotItem>(96);
    static Transform root;

    public static int FreeCount => free.Count;

    public static CellSlotItem Get(CellSlotItem prefab, Transform parent)
    {
        while (free.Count > 0)
        {
            var item = free.Pop();
            if (item == null) continue;   // its scene was unloaded
            item.transform.SetParent(parent, false);
            item.gameObject.SetActive(true);
            item.ResetForReuse();
            return item;
        }
        return Object.Instantiate(prefab, parent);
    }

    public static void Release(CellSlotItem item)
    {
        if (item == null) return;
        item.DetachFromBoard();   // a pooled piece must never be moved or reused by the grid
        if (!item.CanRecycle || !Application.isPlaying)
        {
            Object.Destroy(item.gameObject);
            return;
        }
        item.gameObject.SetActive(false);
        item.transform.SetParent(Root, false);
        free.Push(item);
    }

    /// <summary>
    /// Returns every piece under <paramref name="content"/> to the pool and destroys anything else there,
    /// except the board cloth's parts (content is also the board graphic's own transform).
    /// </summary>
    public static void ReleaseChildren(Transform content)
    {
        if (content == null) return;
        for (int i = content.childCount - 1; i >= 0; i--)
        {
            var child = content.GetChild(i);
            var item = child.GetComponent<CellSlotItem>();
            if (item != null) Release(item);
            else if (!FruitBlast.Board.BoardCloth.Owns(child)) Object.Destroy(child.gameObject);
        }
    }

    static Transform Root
    {
        get
        {
            if (root == null)
            {
                var go = new GameObject("[Piece Pool]");
                go.SetActive(false);   // children stay inactive and invisible
                root = go.transform;
            }
            return root;
        }
    }
}
