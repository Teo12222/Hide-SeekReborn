using Unity.Services.Multiplayer;
using UnityEngine;

public class StartUIScript : MonoBehaviour
{
    
    public void HideMenu(ISession s)
    {
        gameObject.SetActive(false);
    }

    
}
