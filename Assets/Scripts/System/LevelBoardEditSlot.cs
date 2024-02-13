using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class LevelBoardEditSlot : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
{
    public SlotType slotType = SlotType.normal;
    public Vector2Int pos;
    Image ico;
    Sprite sp;
    private void Awake()
    {
        ico = gameObject.AddComponent<Image>();
        sp = MatchBoardMaker.Instance.normalIcons.Randomize();
    }
    private void Update()
    {
        transform.localPosition = MatchBoardMaker.Instance.GetPosition(pos);
        if(slotType != SlotType.empty && ico != null)
        {
            ico.sprite = slotType == SlotType.normal ? sp : MatchBoardMaker.items[slotType].icon;
            ico.rectTransform.sizeDelta = Vector3.one * MatchBoardMaker.Instance.itemSize;
            ico.color = Color.white;
        }
        else
        {
            ico.color = Color.clear; 
            ico.sprite = MatchBoardMaker.items[SlotType.permanent].icon;
        }
    }
    public void OnPointerClick(PointerEventData eventData)
    {
        MatchBoardMaker.Instance.Select(this);
    }
    public void OnPointerEnter(PointerEventData eventData)
    {

    }
    public void OnPointerExit(PointerEventData eventData)
    {

    }
}