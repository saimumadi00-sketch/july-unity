using UnityEngine;

public sealed class EnemyProjectile : MonoBehaviour
{
    const float Radius = 0.15f;
    GameObject shooter;
    Vector3 direction;
    float damage;
    float remaining = 3f;

    public static void Fire(GameObject source, Vector3 target, float amount)
    {
        var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sphere.name = "Enemy Projectile";
        sphere.GetComponent<Collider>().enabled = false;
        sphere.transform.position = source.transform.position;
        sphere.transform.localScale = Vector3.one * (2f * Radius);
        var tint = new MaterialPropertyBlock();
        tint.SetColor("_BaseColor", new Color32(255, 46, 99, 255));
        sphere.GetComponent<Renderer>().sharedMaterial = source.GetComponent<Renderer>().sharedMaterial;
        tint.SetTexture("_BaseMap", Texture2D.whiteTexture);
        sphere.GetComponent<Renderer>().SetPropertyBlock(tint);

        var shot = sphere.AddComponent<EnemyProjectile>();
        shot.shooter = source;
        shot.direction = (target - sphere.transform.position).normalized;
        shot.damage = amount;
    }

    void Update()
    {
        float distance = 14f * Mathf.Min(remaining, Time.deltaTime);
        if (distance <= 0f) return;

        // SphereCastAll is unordered. Allies must not mask a nearer wall or player.
        Collider first = null;
        float nearest = float.PositiveInfinity;
        foreach (var hit in Physics.SphereCastAll(transform.position, Radius, direction, distance,
                     Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.distance >= nearest || hit.collider.gameObject == shooter ||
                hit.collider.GetComponentInParent<EnemyAgent>()) continue;
            first = hit.collider;
            nearest = hit.distance;
        }

        if (first)
        {
            first.GetComponentInParent<IDamageable>()?.TakeDamage(damage, shooter);
            Destroy(gameObject);
            return;
        }
        transform.position += direction * distance;
        remaining -= Time.deltaTime;
        if (remaining <= 0f) Destroy(gameObject);
    }
}
