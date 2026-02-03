using UnityEngine;

public class SoundPlayerEvents : MonoBehaviour
{
    [SerializeField] GameObject austronaut;
    [SerializeField] string[] footstep;
    [SerializeField] string jump;
    [SerializeField] string land;
    public void Footstep()
    {
        if (austronaut.activeSelf) SoundManager.Instance.PlaySoundClipClientRpc(footstep[Random.Range(0, footstep.Length)], transform.position, 0.75f);
    }

    public void Jump()
    {
        if (austronaut.activeSelf) SoundManager.Instance.PlaySoundClipClientRpc(jump, transform.position, 1f);
    }

    public void Land()
    {
        if (austronaut.activeSelf) SoundManager.Instance.PlaySoundClipClientRpc(land, transform.position, 0.5f);
    }
}
