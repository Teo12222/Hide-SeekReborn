using System.Collections;
using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(ObjectPointScan))]
public class HiderDamage : NetworkBehaviour
{
    [SerializeField] float redAmount;
    [SerializeField] GameObject redScreen;
    [SerializeField] CameraShake cameraShake;
    //[SerializeField] GameObject blueScreen;

    ObjectPointScan scan;

    private void Awake()
    {
        scan = GetComponent<ObjectPointScan>();
    }

    [ClientRpc]
    public void ShowTakeDamageClientRpc()
    {
        scan.isRed = true;
        if (IsOwner)
        {
            redScreen.SetActive(true);
            cameraShake.shakeDuration = redAmount / 2f;
        }
        StartCoroutine(ResetRed());

    }

    IEnumerator ResetRed()
    {
        yield return new WaitForSeconds(redAmount);
        scan.isRed = false;
        redScreen.SetActive(false);
    }
}
