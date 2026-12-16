using UnityEngine;
using UnityEngine.SceneManagement;

// Put this on the Player cylinder (next to FPSPlayer).
public class PlayerHealth : MonoBehaviour
{
    public int maxHealth = 100;
    [Tooltip("Old behaviour: reload the scene automatically after dying. Leave OFF to use the death screen from GameMenus.")]
    public bool autoRestart = false;
    public float restartDelay = 3f;

    public int CurrentHealth { get; private set; }
    public bool isDead { get; private set; }

    // the HUD listens to this to flash the screen red
    public event System.Action<int> OnDamaged;

    void Awake()
    {
        CurrentHealth = maxHealth;
    }

    public void TakeDamage(int amount)
    {
        if (isDead) return;

        CurrentHealth -= amount;
        Debug.Log("Player health: " + CurrentHealth);
        OnDamaged?.Invoke(amount);
        // TODO: hurt sound, camera shake

        if (CurrentHealth <= 0) Die();
    }

    public bool IsFullHealth { get { return CurrentHealth >= maxHealth; } }

    // used by health kits. Returns how much health was really restored.
    public int Heal(int amount)
    {
        if (isDead || amount <= 0) return 0;
        int before = CurrentHealth;
        CurrentHealth = Mathf.Min(CurrentHealth + amount, maxHealth);
        return CurrentHealth - before;
    }

    void Die()
    {
        isDead = true;

        var movement = GetComponent<FPSPlayer>();
        if (movement != null) movement.enabled = false;

        // TODO: death screen / jumpscare
        if (autoRestart) Invoke(nameof(Restart), restartDelay);
    }

    void Restart()
    {
        // the scene must be added in File > Build Profiles (or Build Settings)
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }
}