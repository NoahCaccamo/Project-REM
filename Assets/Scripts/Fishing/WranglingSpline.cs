using UnityEngine;

/// <summary>
/// Closed Catmull-Rom loop through child transforms (needs at least 3 children).
/// </summary>
public class WranglingSpline : MonoBehaviour
{
    public Transform[] points;
    [Min(8)] public int samplesPerSegment = 16;

    private Vector3[] samples;
    private float[] cumulative; // arc length at each sample
    private float totalLength;

    public float Length {
        get { EnsureBuilt(); return totalLength; }
    }

    void Awake()
    {
        if (points == null || points.Length == 0)
        {
            points = new Transform[transform.childCount];
            for (int i = 0; i < points.Length; i++) points[i] = transform.GetChild(i);
        }
    }

    private void EnsureBuilt()
    {
        if (samples != null) return;
        if (points == null || points.Length < 3)
        {
            Awake();
        }

        int count = points.Length * samplesPerSegment;
        samples = new Vector3[count + 1];
        cumulative = new float[count + 1];

        for (int i = 0; i <= count; i++)
        {
            samples[i] = EvaluateRaw((float)i / count);
            if (i > 0) cumulative[i] = cumulative[i - 1] + Vector3.Distance(samples[i - 1], samples[i]);
        }
        totalLength = cumulative[count];
    }

    /// <summary>Position at normalized t (0-1, wraps).</summary>
    public Vector3 Evaluate(float t)
    {
        EnsureBuilt();
        t = Mathf.Repeat(t, 1f);
        float target = t * totalLength;

        // Binary search on arc length so speed is constant
        int lo = 0, hi = cumulative.Length - 1;
        while (lo < hi - 1)
        {
            int mid = (lo + hi) / 2;
            if (cumulative[mid] <= target) lo = mid; else hi = mid;
        }
        float seg = cumulative[hi] - cumulative[lo];
        float f = seg > 0.0001f ? (target - cumulative[lo]) / seg : 0f;
        return Vector3.Lerp(samples[lo], samples[hi], f);
    }

    public Vector3 EvaluateTangent(float t)
    {
        Vector3 a = Evaluate(t);
        Vector3 b = Evaluate(t + 0.001f);
        return (b - a).normalized;
    }

    /// <summary>Returns normalized t of the closest point on the spline.</summary>
    public float GetClosestT(Vector3 worldPos, out float distance)
    {
        EnsureBuilt();
        float best = float.MaxValue;
        int bestIndex = 0;
        for (int i = 0; i < samples.Length - 1; i++)
        {
            float d = (samples[i] - worldPos).sqrMagnitude;
            if (d < best) { best = d; bestIndex = i; }
        }
        distance = Mathf.Sqrt(best);
        return cumulative[bestIndex] / totalLength;
    }

    private Vector3 EvaluateRaw(float t)
    {
        int n = points.Length;
        float scaled = Mathf.Repeat(t, 1f) * n;
        int i = Mathf.FloorToInt(scaled) % n;
        float f = scaled - Mathf.Floor(scaled);

        Vector3 p0 = points[(i - 1 + n) % n].position;
        Vector3 p1 = points[i].position;
        Vector3 p2 = points[(i + 1) % n].position;
        Vector3 p3 = points[(i + 2) % n].position;

        float f2 = f * f, f3 = f2 * f;
        return 0.5f * ((2f * p1) + (-p0 + p2) * f
            + (2f * p0 - 5f * p1 + 4f * p2 - p3) * f2
            + (-p0 + 3f * p1 - 3f * p2 + p3) * f3);
    }

    void OnDrawGizmos()
    {
        if (points == null || points.Length < 3)
        {
            if (transform.childCount < 3) return;
            points = new Transform[transform.childCount];
            for (int i = 0; i < points.Length; i++) points[i] = transform.GetChild(i);
        }

        Gizmos.color = Color.cyan;
        Vector3 prev = EvaluateRaw(0f);
        int steps = points.Length * 16;
        for (int i = 1; i <= steps; i++)
        {
            Vector3 p = EvaluateRaw((float)i / steps);
            Gizmos.DrawLine(prev, p);
            prev = p;
        }
        foreach (var p in points) if (p != null) Gizmos.DrawWireSphere(p.position, 0.2f);
    }
}