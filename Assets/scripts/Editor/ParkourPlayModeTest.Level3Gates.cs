using System.Collections;
using UnityEngine;

namespace WarriorWoke.EditorTools
{
    /// <summary>
    /// Level 3's mandatory progression (decision P54), with the capital's enemies set aside (alive): the crates up the
    /// climbing wall, the planks of the second encounter, the courtyard's gate (the third and fourth encounters), the
    /// courtyard's north door (its three guards, P61) and the gatehouse's ledge stay shut while their guards live, and
    /// every guard reaches its encounter's entrance (<see cref="CheckGates"/>).
    /// </summary>
    internal static partial class ParkourPlayModeTest
    {
        private static IEnumerator Level3Gates(Transform capital)
        {
            float o = CapitalLevelBuilder.OriginX, front = CapitalLevelBuilder.HouseX - CapitalLevelBuilder.HouseWidth * 0.5f;
            float crateFace = o - front + CapitalLevelBuilder.CrateDepth, crateZ = CapitalLevelBuilder.Checkpoint1Z, houseFace = o - front;
            float beamZ = CapitalLevelBuilder.BeamZ, courtSouth = CapitalLevelBuilder.CourtyardCenter.z - CapitalLevelBuilder.ArenaHalf;
            float courtNorth = CapitalLevelBuilder.CourtyardCenter.z + CapitalLevelBuilder.ArenaHalf;
            float ledge = CapitalLevelBuilder.EscapeLedgeFace, half = CapitalLevelBuilder.WallHalfWidth, arena = CapitalLevelBuilder.ArenaHalf;
            float back = CapitalLevelBuilder.HouseX + CapitalLevelBuilder.HouseWidth * 0.5f;
            var cases = new[]
            {
                new GateCase { Name = "el primer encuentro (las cajas al muro)", Gate = "Salida_Encuentro_1", Up = true, Entrance = new Vector3(o, 0f, 25f),
                               Attempts = new[] { (new Vector3(crateFace + 3f, 0f, crateZ), Vector3.left), (new Vector3(houseFace + 0.8f, 0f, crateZ - 4.5f), Vector3.forward),
                                                  (new Vector3(houseFace + 0.8f, 0f, crateZ + 4.5f), Vector3.back) } },
                new GateCase { Name = "el segundo encuentro (los tablones)", Gate = "Salida_Encuentro_2", Line = beamZ, Center = o, Entrance = new Vector3(o - 3f, 0f, 64f),
                               Lines = new[] { (beamZ, o - back, o + back, 0f) },
                               Attempts = new[] { (new Vector3(o - 4f, 0f, beamZ - 4f), Vector3.forward), (new Vector3(o, 0f, beamZ - 4f), Vector3.forward), (new Vector3(o + 4f, 0f, beamZ - 4f), Vector3.forward) } },
                new GateCase { Name = "el tercer y el cuarto encuentro (la puerta del patio)", Gate = "Salida_Encuentro_3", Line = courtSouth, Center = o, Entrance = new Vector3(o, 0f, 92f),
                               Lines = new[] { (courtSouth + 1f, o - arena + 0.5f, o + arena - 0.5f, 0f), (CapitalLevelBuilder.PatioWallZ1, o - half, o + half, arena + 0.2f) },
                               Attempts = new[] { (new Vector3(o, 0f, courtSouth - 5f), Vector3.forward), (new Vector3(o + 1.5f, 0f, courtSouth - 5f), Vector3.forward) } },
                // (P61, 2026-11-29) the courtyard's guards hold its north door, the way to the escape
                new GateCase { Name = "los guardias del patio (la puerta norte)", Gate = "Salida_Patio", Line = courtNorth, Center = o, Entrance = new Vector3(o, 0f, CapitalLevelBuilder.CourtyardCenter.z),
                               Lines = new[] { (courtNorth, o - arena + 0.5f, o + arena - 0.5f, 0f) },
                               Attempts = new[] { (new Vector3(o, 0f, courtNorth - 4f), Vector3.forward), (new Vector3(o + 1.5f, 0f, courtNorth - 4f), Vector3.forward) } },
                new GateCase { Name = "el quinto encuentro (la repisa de la caseta)", Gate = "Salida_Encuentro_4", Up = true, Entrance = new Vector3(o, 0f, 133f),
                               Attempts = new[] { (new Vector3(ledge - 1.9f, 0f, 122f), Vector3.right), (new Vector3(ledge - 1.9f, 0f, 129f), Vector3.right), (new Vector3(ledge - 1.9f, 0f, 136f), Vector3.right) } },
            };
            yield return CheckGates("Nivel 3", capital, CapitalLevelBuilder.StartPosition, cases);
        }
    }
}
