using UnityEngine;
using System.Collections.Generic;
[CreateAssetMenu(fileName = "EncounterSO", menuName = "Scriptable Objects/EncounterSO")]
public class EncounterSO : ScriptableObject
{
    public List<EnemySO> enemies;
}
