using UnityEngine;

// Giu cum hat nen (bui lo lung, la luot tren dat) quanh nguoi choi local -> chi can vai chuc hat ma di dau cung thay,
// thay vi rai kin ca map. He hat phai de Simulation Space = World (hat khong chay theo nguoi) va bat Prewarm.
// Nhan vat sinh luc chay nen lay qua LocalPlayerSpawnedEvent (KI-34)
public class PlayerParticleFollower : MonoBehaviour
{
    [SerializeField] private ParticleSystem[] systems;
    [Tooltip("Nguoi choi nhay xa hon muc nay trong 1 frame (m) = teleport: tao lai hat ngay tai cho moi.")]
    [Min(0.1f)]
    [SerializeField] private float teleportDistance = 2f;

    private Transform player;

    void Awake()
    {
        if (systems == null || systems.Length == 0)
        {
#if UNITY_EDITOR
            Debug.LogError($"{nameof(PlayerParticleFollower)} on '{name}' needs Systems assigned in the Inspector. Component disabled.", this);
#endif
            enabled = false;
        }
    }

    void OnEnable()
    {
        if (systems == null || systems.Length == 0)
        {
            return;
        }

        EventManager.SubscribeTo<LocalPlayerSpawnedEvent>(OnLocalPlayerSpawned);
        EventManager.SubscribeTo<LocalPlayerDespawnedEvent>(OnLocalPlayerDespawned);
        if (PlayerNetwork.Local != null)
        {
            player = PlayerNetwork.Local.transform;
        }
    }

    void OnDisable()
    {
        if (systems == null || systems.Length == 0)
        {
            return;
        }

        EventManager.UnsubscribeFrom<LocalPlayerSpawnedEvent>(OnLocalPlayerSpawned);
        EventManager.UnsubscribeFrom<LocalPlayerDespawnedEvent>(OnLocalPlayerDespawned);
        player = null;
    }

    void LateUpdate()
    {
        if (player == null)
        {
            return;
        }

        Vector3 position = player.position;
        float sqrDistance = (position - transform.position).sqrMagnitude;
        if (sqrDistance <= 0f)
        {
            return;
        }

        transform.position = position;
        if (sqrDistance > teleportDistance * teleportDistance)
        {
            RestartSystems();
        }
    }

    private void OnLocalPlayerSpawned(ref LocalPlayerSpawnedEvent eventData)
    {
        player = eventData.Player.transform;
    }

    private void OnLocalPlayerDespawned(ref LocalPlayerDespawnedEvent eventData)
    {
        player = null;
    }

    // Prewarm chi chay khi Play tu trang thai dung han va trong -> hat co san ngay sau khi tele
    private void RestartSystems()
    {
        foreach (ParticleSystem system in systems)
        {
            if (system != null)
            {
                system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                system.Play(true);
            }
        }
    }
}
