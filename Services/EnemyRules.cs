using GameBackend.Api.Models;

namespace GameBackend.Api.Services;

/// <summary>
/// Canonical combat numbers. The host applies these when a match starts.
/// Prefab values on a client are not the source of truth.
/// </summary>
public static class EnemyRules
{
    public static readonly EnemyRuleDto[] All =
    {
        new() { Id = "Ghoul-Blue (Origin) Variant", Health = 100f, Damage = 15f },
        new() { Id = "FreeLichPBR Variant", Health = 150f, Damage = 0f },
        new() { Id = "Monster03_01a Variant", Health = 200f, Damage = 35f },
        new() { Id = "Polygonal Metalon Purple Variant 1", Health = 50f, Damage = 15f },
        new() { Id = "Blitzer", Health = 50f, Damage = 0f },
        new() { Id = "Bolgor", Health = 5000f, Damage = 0f },
        new() { Id = "Re'Sol, Stone Unturned", Health = 5000f, Damage = 0f },
        new() { Id = "Norgeth, Winged Death", Health = 15000f, Damage = 50f }
    };
}
