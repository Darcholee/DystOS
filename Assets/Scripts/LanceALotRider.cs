using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public enum HitZone { None, Head, Chest }

// One knight + horse (player, bot or training dummy).
// Put on the rider's root object (children: Lance with LanceTip, and Rider with the Image and hit boxes).
// Moves the root between leftPoint and rightPoint.
// Distance is the fraction of THIS rider's lane covered (0..1). The controller
// triggers the clash when player.Distance + opponent.Distance >= 1.
//
// Animation is fully code driven: this script swaps the sprite on the rider's Image itself.
// No Animator, controller or clips are used (remove the Animator component from the rider).
public class LanceALotRider : MonoBehaviour
{
    [Header("Parts")]
    [SerializeField] RectTransform lance;
    [Tooltip("UI Images ignore the sprite's own pivot. On = the Lance RectTransform pivot is set from the sprite's pivot at start (the lance stays where it is).")]
    [SerializeField] bool useLanceSpritePivot = true;

    [Header("Animation (code driven)")]
    [Tooltip("The Image that shows the knight and horse (the Rider child). Leave empty to find the first Image that is not part of the lance.")]
    [SerializeField] Image image;
    [Tooltip("Select all the frame sprites in the Project window and drag them onto the array name.")]
    [SerializeField] Sprite[] walkFrames;
    [SerializeField] Sprite[] canterFrames;
    [SerializeField] Sprite[] dieFrames;
    [Tooltip("Speed01 at which tiers 1-4 begin. Tier 1-2 = walk, 3-4 = canter. Below tier 1 = first walk frame.")]
    [SerializeField] float[] tierStart = { 0.02f, 0.25f, 0.5f, 0.75f };
    [Tooltip("Frames per second for tiers 1-4.")]
    [SerializeField] float[] tierFps = { 20f, 30f, 20f, 30f };
    [SerializeField] float dieFps = 12f;
    [Tooltip("Resizes the rider to match each frame's pixel size (relative to the first walk frame), so frames of a different size aren't stretched.")]
    [SerializeField] bool scaleToFrameSize = true;
    [Tooltip("When a frame is taller or shorter, keep the bottom edge (the hooves) in place.")]
    [SerializeField] bool keepBottomFixed = true;

    [Header("Lane (shared left/right points; only their X is used, this rider keeps its own Y)")]
    [SerializeField] RectTransform leftPoint;
    [SerializeField] RectTransform rightPoint;
    [Tooltip("Off = starts left, runs right (player). On = starts right, runs left (bot).")]
    [SerializeField] bool startsOnRight = false;

    [Header("Dummy")]
    [SerializeField] bool isDummy = false;
    [SerializeField] float dummyDistance = 0.5f;

    [Header("Speed (from mash rate)")]
    [SerializeField] float maxSpeed = 0.18f;
    [SerializeField] float maxTapsPerSecond = 8f;
    [SerializeField] float rateWindow = 1f;
    [SerializeField] float acceleration = 0.4f;

    [Header("After a hit (riders that did not die keep moving)")]
    [Tooltip("Presses needed for full speed are multiplied by this after a hit, so mashing can no longer race to the end.")]
    [SerializeField] float coastTapMultiplier = 3f;
    [Tooltip("How fast the speed drops (lane fractions per second squared) when the player is not pressing enough.")]
    [SerializeField] float coastDeceleration = 0.12f;

    [Header("Lance (degrees)")]
    [SerializeField] float minAngle = -35f;
    [SerializeField] float maxAngle = 35f;
    [SerializeField] float gravity = 90f;
    [SerializeField] float upKick = 45f;
    [SerializeField] float downKick = 25f;
    [SerializeField] float drag = 1f;
    [SerializeField] float maxAngularSpeed = 120f;

    [Header("Lance fall (when the die animation plays)")]
    [Tooltip("Falling acceleration of the lance, canvas units per second squared.")]
    [SerializeField] float lanceFallGravity = 600f;
    [Tooltip("Angle the lance swings down to while it falls (negative = pointing down).")]
    [SerializeField] float lanceFallAngle = -20f;
    [Tooltip("How fast it swings down, degrees per second.")]
    [SerializeField] float lanceFallSpin = 250f;

    [Header("Hit boxes (empty RectTransforms, children of this rider)")]
    [Tooltip("Covers the head. Only its vertical range is used.")]
    [SerializeField] RectTransform headBox;
    [Tooltip("Covers the chest. Only its vertical range is used.")]
    [SerializeField] RectTransform chestBox;
    [Tooltip("Empty child of the Lance, placed at the very tip of the lance sprite.")]
    [SerializeField] RectTransform lanceTip;

    const int Walk = 0, Canter = 1, Die = 2;

    readonly Queue<float> taps = new Queue<float>();
    float speed, angle, angularVelocity;
    bool running, dead, coasting, lanceLanded;
    float lanceFallVelocity;
    Vector3 lanceStartPos;

    int current = -1;
    Vector2 baseSize, refSize;
    float baseY;
    float frame;

    public bool IsDummy => isDummy;
    public bool Running => running;
    public float Distance { get; private set; }
    public float LanceAngle => angle;
    public float Speed01 => maxSpeed > 0f ? speed / maxSpeed : 0f;

    readonly Vector3[] corners = new Vector3[4];

    // World-space values (screen pixels on an overlay canvas). UnitScale converts canvas units to world.
    public float UnitScale => Mathf.Abs(transform.lossyScale.y);
    public float TipY => lanceTip != null ? lanceTip.position.y : float.NaN;
    public float ChestCenterY => chestBox != null ? chestBox.TransformPoint(chestBox.rect.center).y : transform.position.y;

    bool TipInBox(RectTransform box, float y)
    {
        if (box == null || float.IsNaN(y)) return false;
        box.GetWorldCorners(corners);
        float min = Mathf.Min(corners[0].y, corners[1].y, corners[2].y, corners[3].y);
        float max = Mathf.Max(corners[0].y, corners[1].y, corners[2].y, corners[3].y);
        return y >= min && y <= max;
    }

    // Actual contact: the attacker's lance tip is physically inside one of THIS rider's boxes (head first).
    public HitZone GetContact(LanceALotRider attacker)
    {
        if (attacker.lanceTip == null) return HitZone.None;
        Vector3 tip = attacker.lanceTip.position;
        if (TipTouches(headBox, tip)) return HitZone.Head;
        if (TipTouches(chestBox, tip)) return HitZone.Chest;
        return HitZone.None;
    }

    static bool TipTouches(RectTransform box, Vector3 worldPoint)
    {
        if (box == null) return false;
        return box.rect.Contains(box.InverseTransformPoint(worldPoint));
    }

    // Which of THIS rider's boxes the attacker's lance tip is level with (head checked first).
    // At the clash both riders share the same X, so only the vertical position matters.
    public HitZone GetHit(LanceALotRider attacker)
    {
        float y = attacker.TipY;
        if (TipInBox(headBox, y)) return HitZone.Head;
        if (TipInBox(chestBox, y)) return HitZone.Chest;
        return HitZone.None;
    }

    void Awake()
    {
        if (image == null) image = FindVisual();
        ApplyLancePivot();
        if (lance != null) lanceStartPos = lance.localPosition;
        baseSize = Visual.sizeDelta;
        baseY = Visual.anchoredPosition.y;
        if (walkFrames != null && walkFrames.Length > 0 && walkFrames[0] != null) refSize = walkFrames[0].rect.size;
        if (tierStart == null || tierStart.Length != 4) tierStart = new[] { 0.02f, 0.25f, 0.5f, 0.75f };
        if (tierFps == null || tierFps.Length != 4) tierFps = new[] { 20f, 30f, 20f, 30f };
        ResetRider();
    }

    // The object that shows the rider sprite (the "Rider" child). Used for resizing and for the ground line.
    RectTransform Visual => image != null ? image.rectTransform : (RectTransform)transform;

    Image FindVisual()
    {
        foreach (Image im in GetComponentsInChildren<Image>(true))
        {
            if (lance != null && im.transform.IsChildOf(lance)) continue;
            return im;
        }
        return null;
    }

    void ApplyLancePivot()
    {
        if (!useLanceSpritePivot || lance == null) return;
        Image li = lance.GetComponent<Image>();
        if (li == null || li.sprite == null) return;

        Sprite sp = li.sprite;
        Vector2 newPivot = new Vector2(sp.pivot.x / sp.rect.width, sp.pivot.y / sp.rect.height);
        Vector2 shift = Vector2.Scale(newPivot - lance.pivot, lance.rect.size);
        lance.pivot = newPivot;
        lance.anchoredPosition += new Vector2(shift.x * lance.localScale.x, shift.y * lance.localScale.y);
    }

    Sprite[] Frames(int idx) { return idx == Canter ? canterFrames : idx == Die ? dieFrames : walkFrames; }

    // Shows frame f (a float frame index) of animation idx.
    void Show(int idx, float f)
    {
        Sprite[] arr = Frames(idx);
        if (image == null || arr == null || arr.Length == 0) return;
        current = idx;
        frame = f;
        Sprite sp = arr[Mathf.Clamp(Mathf.FloorToInt(f), 0, arr.Length - 1)];
        image.sprite = sp;
        if (scaleToFrameSize && sp != null && refSize.x > 0f && refSize.y > 0f)
        {
            RectTransform rt = Visual;
            Vector2 size = new Vector2(baseSize.x * sp.rect.width / refSize.x, baseSize.y * sp.rect.height / refSize.y);
            rt.sizeDelta = size;
            if (keepBottomFixed)   // pivot-relative shift keeps the bottom edge where it started
                rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, baseY + rt.pivot.y * (size.y - baseSize.y));
        }
    }

    public void ResetRider()
    {
        running = false;
        dead = false;
        coasting = false;
        speed = 0f;
        taps.Clear();
        angle = 0f;   // horizontal
        angularVelocity = 0f;
        if (lance != null)
        {
            lance.localRotation = Quaternion.identity;
            lance.localPosition = lanceStartPos;
        }
        lanceLanded = false;
        lanceFallVelocity = 0f;
        Distance = isDummy ? dummyDistance : 0f;
        Apply();
        Show(Walk, 0f);   // default frame
    }

    public void Begin() { running = !isDummy; }
    public void Stop() { running = false; }

    // Keeps a surviving rider moving after the round is decided, but much harder to speed up.
    public void Coast()
    {
        if (dead || isDummy) return;
        coasting = true;
        running = true;
    }

    public void Tap() { if (running) taps.Enqueue(Time.time); }

    public void NudgeUp()
    {
        if (running) angularVelocity = Mathf.Min(angularVelocity + upKick, maxAngularSpeed);
    }

    public void NudgeDown()
    {
        if (running) angularVelocity = Mathf.Max(angularVelocity - downKick, -maxAngularSpeed);
    }

    public void PlayDie()
    {
        running = false;
        if (dieFrames == null || dieFrames.Length == 0) return;
        dead = true;
        Show(Die, 0f);
    }

    void Update()
    {
        float dt = Time.deltaTime;

        if (dead)
        {
            Show(Die, Mathf.Min(frame + dt * dieFps, dieFrames.Length - 0.001f));
            FallLance(dt);
            return;
        }

        if (!running) return;   // lance and horse stay put until the charge starts

        angularVelocity -= gravity * dt;
        angularVelocity *= Mathf.Exp(-drag * dt);
        angle += angularVelocity * dt;
        if (angle < minAngle) { angle = minAngle; angularVelocity = Mathf.Max(0f, angularVelocity); }
        if (angle > maxAngle) { angle = maxAngle; angularVelocity = Mathf.Min(0f, angularVelocity); }
        if (lance != null) lance.localRotation = Quaternion.Euler(0f, 0f, angle);

        while (taps.Count > 0 && Time.time - taps.Peek() > rateWindow) taps.Dequeue();
        float rate = taps.Count / Mathf.Max(0.1f, rateWindow);
        float need = maxTapsPerSecond * (coasting ? coastTapMultiplier : 1f);
        float target = maxSpeed * Mathf.Clamp01(rate / Mathf.Max(0.1f, need));

        speed = Mathf.MoveTowards(speed, target, (coasting && target < speed ? coastDeceleration : acceleration) * dt);
        Distance = Mathf.Clamp01(Distance + speed * dt);
        Apply();
        UpdateAnimation(dt);
    }

    // The lance drops and swings down until its tip reaches the ground (bottom of the rider sprite).
    void FallLance(float dt)
    {
        if (lance == null || lanceLanded) return;

        lanceFallVelocity += lanceFallGravity * dt;
        angle = Mathf.MoveTowards(angle, lanceFallAngle, lanceFallSpin * dt);
        lance.localRotation = Quaternion.Euler(0f, 0f, angle);
        lance.position += Vector3.down * (lanceFallVelocity * dt * UnitScale);

        Visual.GetWorldCorners(corners);
        float ground = corners[0].y;                       // bottom of the rider sprite
        float low = float.IsNaN(TipY) ? lance.position.y : TipY;
        if (low <= ground)
        {
            lance.position += Vector3.up * (ground - low); // rest exactly on the ground
            lanceLanded = true;
        }
    }

    void UpdateAnimation(float dt)
    {
        int tier = 0;
        for (int i = 0; i < tierStart.Length; i++)
            if (Speed01 >= tierStart[i]) tier = i + 1;

        if (tier == 0) return;   // hold current frame

        int idx = tier >= 3 ? Canter : Walk;
        Sprite[] arr = Frames(idx);
        if (arr == null || arr.Length == 0) return;

        float f = frame;
        Sprite[] old = current >= 0 ? Frames(current) : null;
        if (idx != current && old != null && old.Length > 0)   // keep the loop position when switching
            f = frame / old.Length * arr.Length;

        f = (f + dt * tierFps[tier - 1]) % arr.Length;
        Show(idx, f);
    }

    void Apply()
    {
        if (leftPoint == null || rightPoint == null) return;
        float from = (startsOnRight ? rightPoint : leftPoint).position.x;
        float to = (startsOnRight ? leftPoint : rightPoint).position.x;
        Vector3 p = transform.position;
        p.x = Mathf.Lerp(from, to, Distance);
        transform.position = p;
    }
}