using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

public class SoundManager : NetworkBehaviour
{
    [SerializeField] AudioSource soundObject;
    public static SoundManager Instance;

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

    public AudioSource PlaySoundClip(string clipName, Vector3 spawnPoint, float volume) 
    {
        AudioSource audioSource = Instantiate(soundObject, spawnPoint, Quaternion.identity);
        audioSource.clip = SoundsDatabase.Instance.GetSound(clipName);
        audioSource.volume = volume;
        audioSource.Play();
        Destroy(audioSource.gameObject, audioSource.clip.length);
        return audioSource;
    }

    [ClientRpc]
    public void PlaySoundClipClientRpc(string clipName, Vector3 spawnPoint, float volume)
    {
        AudioSource audioSource = Instantiate(soundObject, spawnPoint, Quaternion.identity);
        audioSource.clip = SoundsDatabase.Instance.GetSound(clipName);
        audioSource.volume = volume;
        audioSource.Play();
        Destroy(audioSource.gameObject, audioSource.clip.length);
        //return audioSource;
    }

    public void PlaySoundClick2D(string clipName)
    {
        AudioSource audioSource = Instantiate(soundObject, transform.position, Quaternion.identity);
        audioSource.spatialBlend = 0;
        audioSource.clip = SoundsDatabase.Instance.GetSound(clipName);
        audioSource.volume = 1f;
        audioSource.Play();
        Destroy(audioSource.gameObject, audioSource.clip.length);
    }
}
