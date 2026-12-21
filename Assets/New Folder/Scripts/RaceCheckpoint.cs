using UnityEngine;

public class RaceCheckpoint : MonoBehaviour
{
    public RaceProgressTracker tracker;
    public int checkpointIndex;
    public bool isFinishLine;

    void OnTriggerEnter(Collider other)
    {
        if (tracker == null)
            return;

        PlayerCarController player = other.GetComponentInParent<PlayerCarController>();

        if (player != null)
            tracker.ReachCheckpoint(this);
    }
}
