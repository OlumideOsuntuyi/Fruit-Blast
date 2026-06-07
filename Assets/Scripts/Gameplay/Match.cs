using System.Collections;

using FruitBlast;
using FruitBlast.Data;
using FruitBlast.Effects;

using UnityEngine;

public class Match : MonoBehaviour
{
    [SerializeField] private float moveTime = 0.3f;
    [SerializeField] private SpriteRenderer icon;
    [SerializeField] private TrailRenderer trail;
    [SerializeField] private ParticleSystem particle;
    internal AudioSource create, destroy, use;
    public Slot slot;
    public Vector2Int Position => slot.pos;
    private void Awake()
    {
        create = gameObject.AddComponent<AudioSource>();
        destroy = gameObject.AddComponent<AudioSource>();
        use = gameObject.AddComponent<AudioSource>();
        create.playOnAwake = false;
        create.volume = 0.4f;
        destroy.playOnAwake = false;
        use.playOnAwake = false;
    }
    public void Set(Slot slot)
    {
        this.slot = slot;
        var details = slot.details;
        if (slot.id > 0 && details != null)
        {
            create.clip = details.oncreate;
            destroy.clip = details.ondestroy;
            use.clip = details.onUse;
            if(slot.phase is not (MatchItem.Phase.target))
            {
                create.Play();
            }
            icon.sprite = details.icon;
            icon.color = Color.white;
            icon.transform.localScale = Vector3.one * details.sizeMultiplier;
        }
        else if(slot.id < 0)
        {
            icon.sprite = details.icon;
            icon.color = Color.white;
            icon.transform.localScale = Vector3.one * details.sizeMultiplier;
        }
        else
        {
            icon.color = Color.clear;
        }

        //icon.size = AdaptiveScreen.ScreenScale * Gameplay.Instance.board.UI.itemSize * Vector3.one;

        if(slot.phase is MatchItem.Phase.colorbomb)
        {
            ParticleManager.Spawn(ParticleManager.BUBBLES, transform);
        }else if(slot.phase is not MatchItem.Phase.normal)
        {
            ParticleManager.Spawn(ParticleManager.STARS, transform);
        }

        if(slot.phase is not MatchItem.Phase.normal)
        {
            particle.Play();
        }
        else
        {
            particle.Stop();
        }
        if(slot.id > 0)
        {
            trail.enabled = true;
            (float curveWidth, float duration, Gradient colorGradient) = MatchItemData.Instance.GetTrailInfo(slot);
            trail.startWidth = curveWidth;
            trail.time = duration;
            trail.colorGradient = colorGradient;
        }
        else
        {
            trail.enabled = false;
        }
        Move();
    }
    internal void Move()
    {
        _ = StartCoroutine(OnMove());
    }
    internal void OnFailedSwap(Vector3 target)
    {
        _ = StartCoroutine(OnFailSwap(target));
    }
    internal bool popped;
    internal void Pop()
    {
        if (!popped)
        {
            popped = true;
            {
                slot.id = 0;
                slot.phase = MatchItem.Phase.normal;
                MatchBoard.Instance.board.boardItems[slot.pos.x, slot.pos.y] = null;
            }
            _ = StartCoroutine(OnPop());
        }
        else
        {
            Debug.LogWarning("cannot pop already popped match");
        }
    }
    internal void PopSearch()
    {
        if (!popped)
        {
            _ = StartCoroutine(OnPopSearch());
        }
    }
    IEnumerator OnPopSearch()
    {
        popped = true;
        float time = 0;
        var slotT = Gameplay.Instance.board.ActivateSearch(slot);
        var pos = Gameplay.Instance.board.GetPosition(slot.pos);
        var ePos = Gameplay.Instance.board.GetPosition(slotT.pos);
        use.volume = 1;
        use.loop = true;
        use.Play();
        float searchTime = .75f;
        while (time < searchTime)
        {
            time += Time.deltaTime;
            transform.localPosition = Vector3.Lerp(pos, ePos, time / searchTime);
            yield return null;
        }
        transform.localScale = Vector3.zero;
        use.Stop();
        Gameplay.Instance.board.Pop(slotT);
        destroy.volume = slot.phase == MatchItem.Phase.normal ? .2f : .85f;
        destroy.Play();
        slot.id = 0;
        slot.phase = MatchItem.Phase.normal;
        MatchBoard.Instance.queuedPops.Add(slot.pos);
        Destroy(gameObject, .5f);
        yield return null;
    }
    IEnumerator OnPop()
    {
        trail.enabled = false;
        float time = 0;
        transform.parent = null;
        hideFlags = HideFlags.HideAndDontSave;
        Vector3 pos = transform.position;
        var endPos = pos + (Vector3.down * 2000);
        destroy.volume = slot.phase == MatchItem.Phase.normal ? .2f : .85f;
        destroy.Play();
        while(time < 2f)
        {
            time += Time.deltaTime;
            transform.position = Vector3.Slerp(pos, endPos, time / 2f);
            yield return null;
        }
        Destroy(gameObject, 0.1f);
        yield break;
    }
    IEnumerator OnFailSwap(Vector3 target)
    {
        var original = Gameplay.Instance.board.GetPosition(slot.pos);
        float time = 0;
        float moveTime = this.moveTime * .5f;
        while (time < moveTime)
        {
            time += Time.deltaTime;
            transform.localPosition = Vector3.Lerp(transform.localPosition, target, time / moveTime);
            yield return null;
        }
        time = 0;
        while (time < moveTime)
        {
            time += Time.deltaTime;
            transform.localPosition = Vector3.Lerp(target, original, time / moveTime);
            yield return null;
        }
        yield break;
    }
    IEnumerator OnMove()
    {
        Vector3 pos = Gameplay.Instance.board.GetPosition(slot.pos);
        trail.enabled = slot.id > 0;
        if(slot.id > 0)
        {
            trail.colorGradient = slot.details.trailGradient;
        }
        if(pos != transform.localPosition)
        {
            float time = 0;
            while(time < moveTime)
            {
                time += Time.deltaTime;
                transform.localPosition = Vector3.Lerp(transform.localPosition, pos, time / moveTime);
                yield return null;
            }
        }
        else
        {

        }
        yield break;
    }
    internal void End()
    {
        if (!popped)
        {
            popped = true;
            _ = StartCoroutine(OnEnd());
        }
    }
    IEnumerator OnEnd()
    {
        float time = 0;
        transform.parent = null;
        var endpos = (transform.position + Vector3.down * 2500);
        while(time < 2)
        {
            time += Time.deltaTime;
            transform.position = Vector3.Lerp(transform.position, endpos, time / 2f);
            yield return null;
        }
        Destroy(gameObject, .05f);
        yield break;
    }
}
