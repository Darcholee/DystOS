using UnityEngine;

// Fixed-difficulty bot. Put next to a LanceALotRider. The controller calls SetTargetY() each round.
[RequireComponent(typeof(LanceALotRider))]
public class LanceALotBot : MonoBehaviour
{
    [SerializeField] float tapsPerSecond = 6f;
    [Range(0f, 1f)][SerializeField] float tapJitter = 0.3f;
    [SerializeField] float reactionInterval = 0.12f;   // how often it adjusts the lance
    [Tooltip("Canvas units of tolerance around the target height.")]
    [SerializeField] float deadband = 3f;

    LanceALotRider rider;
    float targetY;
    float tapTimer, reactTimer;

    void Awake() { rider = GetComponent<LanceALotRider>(); }

    // World-space Y the bot tries to hold its lance tip at.
    public void SetTargetY(float y) { targetY = y; }

    void Update()
    {
        if (!rider.Running) return;

        tapTimer -= Time.deltaTime;
        if (tapTimer <= 0f)
        {
            rider.Tap();
            tapTimer = (1f / tapsPerSecond) * (1f + Random.Range(-tapJitter, tapJitter));
        }

        reactTimer -= Time.deltaTime;
        if (reactTimer <= 0f)
        {
            reactTimer = reactionInterval;
            float tip = rider.TipY;
            if (float.IsNaN(tip)) return;
            float tol = deadband * rider.UnitScale;
            if (tip < targetY - tol) rider.NudgeUp();
            else if (tip > targetY + tol) rider.NudgeDown();
        }
    }
}