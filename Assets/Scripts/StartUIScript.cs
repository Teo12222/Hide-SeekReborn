
using Unity.Services.Multiplayer;
using Unity.Services.Vivox;
using UnityEngine;
using UnityEngine.InputSystem;

public class StartUIScript : MonoBehaviour
{
    [SerializeField] GameObject startMenu;
    [SerializeField] GameObject pauseMenu;
    [SerializeField] GameObject menu;
    InputAction pause;
    PlayerMovement playerController;
    VivoxPlayer vivoxPlayer;

    private void Start()
    {
        pauseMenu.SetActive(false);
        menu.SetActive(false);
        //InitializeAsync();
    }

    /*async void InitializeAsync()
    {
        //await UnityServices.InitializeAsync();
        //await AuthenticationService.Instance.SignInAnonymouslyAsync();

        await VivoxService.Instance.InitializeAsync();
    }*/

    //public async void FirstJoinChat()
    //{
    //    Debug.Log("Joining CHat"); 
    //    LoginOptions options = new LoginOptions();
    //    options.DisplayName = "UserDisplayName";
    //    options.EnableTTS = true;
    //    await VivoxService.Instance.LoginAsync(options);

    //    Debug.Log("Joining CHat1");
    //    ChannelOptions channelOptions = new ChannelOptions();
    //    channelOptions.MakeActiveChannelUponJoining = true;
    //    await VivoxService.Instance.JoinEchoChannelAsync(channelName, ChatCapability.AudioOnly, channelOptions);

    //    Debug.Log("Joining CHa2t");
    //    //VivoxService.Instance.UnmuteInputDevice();
    //    Debug.Log("Joining CHat3");
    //}

    public void HideMenu(ISession s)
    {
        menu.SetActive(false);
        startMenu.SetActive(false);

        //FirstJoinChat();
    }


    public async void QuitGame()
    {
        await VivoxService.Instance.LogoutAsync();
        Application.Quit();
    }

    public void SetPauseInput(PlayerInput playerInput, PlayerMovement player, VivoxPlayer vivox)
    {
        playerController = player;
        pause = playerInput.actions?["Pause"];
        // Enable either the whole map or the single action
        if (!pause.actionMap.enabled) pause.actionMap.Enable();
        if (!pause.enabled) pause.Enable();
        pause.performed += Pause;
        vivoxPlayer = vivox; 
        //await vivoxPlayer.LogInToVivoxAndJoinAsync();
    }

    public void DisablePauseInput()
    {
        if (pause != null)
            pause.performed -= Pause;
    }

    void Pause(InputAction.CallbackContext ctx)
    {
        PublicPause();
    }

    public void PublicPause()
    {
        Debug.Log("pause");
        if (pauseMenu.activeSelf)
        {
            pauseMenu.SetActive(false);
            playerController.enabled = true;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        else
        {
            pauseMenu.SetActive(true);
            playerController.enabled = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    public void Back()
    {
        menu.SetActive(false);
    }

    public void OpenMenu()
    {
        menu.SetActive(true);
    }
}
