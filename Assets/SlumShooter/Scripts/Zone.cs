using System;
using System.Collections.Generic;
using UnityEngine;

// One area of the slum. It is liberated when every gang member assigned to it is down.
public class Zone : MonoBehaviour
{
    public string displayName = "Zone";
    public Vector2 min;   // x, z
    public Vector2 max;   // x, z
    public Color mapColor = new Color(0.8f, 0.4f, 0.3f);
    public bool isFinalZone;

    public static readonly List<Zone> All = new List<Zone>();
    public static event Action<Zone> AnyLiberated;

    readonly List<EnemyAI> enemies = new List<EnemyAI>();
    public bool IsLiberated { get; private set; }

    public int AliveCount
    {
        get
        {
            int n = 0;
            foreach (var e in enemies) if (e != null && !e.IsDead) n++;
            return n;
        }
    }

    public int TotalCount => enemies.Count;

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    public void Register(EnemyAI enemy)
    {
        if (!enemies.Contains(enemy)) enemies.Add(enemy);
    }

    public bool Contains(Vector3 p) => p.x >= min.x && p.x <= max.x && p.z >= min.y && p.z <= max.y;

    void Update()
    {
        if (IsLiberated || enemies.Count == 0) return;
        if (AliveCount == 0)
        {
            IsLiberated = true;
            AnyLiberated?.Invoke(this);
        }
    }

    public static Zone At(Vector3 p)
    {
        foreach (var z in All) if (z.Contains(p)) return z;
        return null;
    }

    public static int LiberatedCount(bool excludeFinal)
    {
        int n = 0;
        foreach (var z in All) if (z.IsLiberated && !(excludeFinal && z.isFinalZone)) n++;
        return n;
    }
}
