using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Put this on an empty object called "Difficulty" in the GAME scene (not the menu scene).
//
// The difficulty picked in the main menu decides:
//   - how many monsters are switched on, PER FLOOR (Floor 1 Count / Floor 2 Count for each difficulty)
//   - the stats those monsters get (damage, health, speeds, sight range...)
//
// Drag the monsters that stand on the 1st floor into "Floor 1 Monsters" and the ones on the 2nd floor into
// "Floor 2 Monsters". The first N of each list are switched on, the rest are switched off.
// Easy = 1 + 1 monsters (one for each floor); the higher difficulties switch on more.
[DefaultExecutionOrder(-200)]      // runs before the monsters wake up, so their stats are already set
public class DifficultyApplier : MonoBehaviour
{
    [Serializable]
    public class Level
    {
        [Header("Monster count")]
        [Tooltip("How many monsters are active on the 1st floor (the first N in the Floor 1 Monsters list)")]
        public int floor1Count = 1;
        [Tooltip("How many monsters are active on the 2nd floor (the first N in the Floor 2 Monsters list)")]
        public int floor2Count = 1;

        [Header("Monster stats")]
        public int damage = 34;                 // damage per hit on the player
        public float maxHealth = 300f;
        public float patrolSpeed = 1.5f;        // walking around, not hunting
        public float searchSpeed = 2.5f;        // checking where it last saw / heard you
        public float chaseSpeed = 2.5f;         // running after you
        public float sightRange = 15f;
        public float attackCooldown = 0.5f;     // pause between attacks (smaller = more dangerous)

        public int TotalCount { get { return floor1Count + floor2Count; } }

        public Level() { }

        public Level(int floor1, int floor2, int damage, float health, float patrol, float search, float chase, float sight, float cooldown)
        {
            floor1Count = floor1; floor2Count = floor2; this.damage = damage; maxHealth = health;
            patrolSpeed = patrol; searchSpeed = search; chaseSpeed = chase;
            sightRange = sight; attackCooldown = cooldown;
        }
    }

    [Header("Monsters in this scene (the first N of each list are used, the rest are switched off)")]
    public MonsterAI[] floor1Monsters;
    public MonsterAI[] floor2Monsters;

    [Header("Difficulty settings")]
    //                                       floor1 floor2 dmg  health patrol search chase sight cooldown
    public Level easy = new Level(1, 1, 20, 200f, 1.2f, 1.8f, 2.2f, 12f, 1.0f);    // 2 monsters
    public Level normal = new Level(2, 1, 34, 300f, 1.5f, 2.5f, 2.8f, 15f, 0.5f);    // 3 monsters
    public Level difficult = new Level(2, 2, 50, 400f, 1.8f, 3.0f, 3.4f, 18f, 0.3f);    // 4 monsters

    [Header("If both lists above are empty")]
    [Tooltip("Every monster in the scene is used. Those standing this many metres above the player's start position count as 2nd floor.")]
    public float floor2MinHeight = 2.5f;

    [Header("Testing")]
    [Tooltip("Editor only: ignore the main menu choice and use the difficulty below")]
    public bool useTestDifficulty;
    public Difficulty testDifficulty = Difficulty.Normal;

    void Awake()
    {
        Difficulty d = (useTestDifficulty && Application.isEditor) ? testDifficulty : GameSettings.Selected;
        Level level = d == Difficulty.Easy ? easy : (d == Difficulty.Normal ? normal : difficult);

        bool noFloor1 = floor1Monsters == null || floor1Monsters.Length == 0;
        bool noFloor2 = floor2Monsters == null || floor2Monsters.Length == 0;
        if (noFloor1 && noFloor2) SplitByHeight();

        int on1 = Activate(floor1Monsters, level.floor1Count, level, "Floor 1", d);
        int on2 = Activate(floor2Monsters, level.floor2Count, level, "Floor 2", d);

        Debug.Log("Difficulty: " + d + " - " + (on1 + on2) + " monster(s) active (floor 1: " + on1 + ", floor 2: " + on2 + ")");
    }

    // switches on the first 'count' monsters of the list, switches off the others, and gives the active ones their stats
    static int Activate(MonsterAI[] list, int count, Level level, string floorName, Difficulty d)
    {
        if (list == null) list = new MonsterAI[0];

        if (count > list.Length)
        {
            Debug.LogWarning("DifficultyApplier: " + d + " wants " + count + " monster(s) on " + floorName + " but only "
                             + list.Length + " are in its list. Duplicate a monster, place it on that floor and add it to the list.");
        }

        int active = 0;
        for (int i = 0; i < list.Length; i++)
        {
            MonsterAI m = list[i];
            if (m == null) continue;

            bool on = i < count;
            m.gameObject.SetActive(on);
            if (!on) continue;

            Apply(m, level);
            active++;
        }
        return active;
    }

    // used when the lists were left empty: sort every monster into floor 1 / floor 2 by its height
    void SplitByHeight()
    {
        MonsterAI[] all = FindObjectsByType<MonsterAI>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                          .OrderBy(m => m.name).ToArray();

        FPSPlayer player = FindFirstObjectByType<FPSPlayer>();
        float baseY = player != null ? player.transform.position.y : (all.Length > 0 ? all.Min(m => m.transform.position.y) : 0f);

        List<MonsterAI> f1 = new List<MonsterAI>();
        List<MonsterAI> f2 = new List<MonsterAI>();
        foreach (MonsterAI m in all)
        {
            if (m.transform.position.y >= baseY + floor2MinHeight) f2.Add(m);
            else f1.Add(m);
        }
        floor1Monsters = f1.ToArray();
        floor2Monsters = f2.ToArray();
    }

    static void Apply(MonsterAI m, Level level)
    {
        m.attackDamage = level.damage;
        m.patrolSpeed = level.patrolSpeed;
        m.searchSpeed = level.searchSpeed;
        m.chaseSpeed = level.chaseSpeed;
        m.sightRange = level.sightRange;
        m.attackCooldown = level.attackCooldown;

        MonsterHealth health = m.GetComponent<MonsterHealth>();
        if (health != null) health.maxHealth = level.maxHealth;
    }
}