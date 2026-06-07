using System.Collections;

using FruitBlast.Data;

using UnityEngine;

namespace FruitBlast.Prefab
{
    public class SpecialEffectPrefab : MonoBehaviour
    {
        public const float STRIPED_SPEED = .3F;
        public const float COLORBOMB_SPEED = .3f;
        public void OnPopSpecial(Slot slot)
        {
            switch(slot.phase)
            {
                case MatchItem.Phase.horizontalStriped or MatchItem.Phase.verticalStriped:
                    {
                        _ = StartCoroutine(OnStriped(slot.pos, slot.phase));
                    }break;
                case MatchItem.Phase.colorbomb:
                    {
                        _ = StartCoroutine(OnColor(slot.pos, slot.id));
                    }break;
                default:break;
            }
        }
        IEnumerator OnColor(Vector2Int slotPosition, int id)
        {
            var sameColor = MatchBoard.Instance.board.OfSameID(id);
            foreach(var slot in sameColor)
            {
                _ = StartCoroutine(MoveColorBombToSlot(slotPosition, slot.pos));
            }
            float time = 0;
            while(time < COLORBOMB_SPEED)
            {
                time += Time.deltaTime;
                yield return new WaitForEndOfFrame();
            }
            Destroy(gameObject, .1f);
            yield break;
        }
        IEnumerator MoveColorBombToSlot(Vector2Int start, Vector2Int end)
        {
            var trailP = MatchItemData.Instance.specialEffectTrails.Find(p => p.phase == MatchItem.Phase.colorbomb);
            var trailClone = Instantiate(trailP.trail, transform);
            Vector3 startPos = MatchBoard.Instance.GetPosition(start);
            Vector3 endPos = MatchBoard.Instance.GetPosition(end);
            float time = 0;
            while (time < COLORBOMB_SPEED)
            {
                time += Time.deltaTime;
                trailClone.transform.LookAt(endPos);
                trailClone.transform.position = Vector3.Lerp(startPos, endPos, time / COLORBOMB_SPEED);
                yield return new WaitForEndOfFrame();
            }
            yield break;
        }
        IEnumerator OnStriped(Vector2Int slotPosition, MatchItem.Phase phase)
        {
            var trailP = MatchItemData.Instance.specialEffectTrails.Find(p => p.phase == MatchItem.Phase.verticalStriped);
            var trailA = Instantiate(trailP.trail, transform);
            var trailB = Instantiate(trailP.trail, transform);

            float time = -0.05f;
            Vector2Int[] endSlots = new Vector2Int[2] { new(), new() };
            Vector3[] endPositions = new Vector3[2] {new(), new()};
            Vector3 startPosition = MatchBoard.Instance.GetPosition(slotPosition);
            if(phase == MatchItem.Phase.verticalStriped)
            {
                endSlots[0] = new Vector2Int(slotPosition.x, Mathf.Min(0, slotPosition.y));
                endSlots[1] = new Vector2Int(slotPosition.x, Mathf.Max(MatchBoard.Instance._info.size.y, slotPosition.y));
            }
            else
            {
                endSlots[0] = new Vector2Int(Mathf.Min(0, slotPosition.x), slotPosition.y);
                endSlots[1] = new Vector2Int(Mathf.Max(MatchBoard.Instance._info.size.x, slotPosition.x), slotPosition.y);
            }
            for (int p = 0; p < 2; p++)
            {
                endPositions[p] = MatchBoard.Instance.GetPosition(endSlots[p]);
            }
            while(time < STRIPED_SPEED)
            {
                time += Time.deltaTime;
                float range = time / STRIPED_SPEED;
                trailA.transform.position = Vector3.LerpUnclamped(startPosition, endPositions[0], range);
                trailB.transform.position = Vector3.LerpUnclamped(startPosition, endPositions[1], range);
                yield return new WaitForEndOfFrame();
            }
            Destroy(gameObject, .1f);
            yield break;
        }
    }
}