using System;
using UnityEngine;



public class SoundsDatabase : MonoBehaviour
{
    [SerializeField] SoundInfo[] sounds;
    public static SoundsDatabase Instance;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
        }
        else
        {
            Instance = this;
        }
    }
    public AudioClip GetSound(string soundName)
    {
        for (int i = 0; i < sounds.Length; i++)
        {
            if (sounds[i].name == soundName)
            {
                return sounds[i].clip;
            }
        }
        return null;
    }
}
[Serializable]
class SoundInfo
{
    public string name;
    public AudioClip clip;
}
