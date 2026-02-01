using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using Unity.Services.Vivox;
using UnityEngine;
using UnityEngine.InputSystem;

public class StartUIScript : NetworkBehaviour
{
    [SerializeField] GameObject startMenu;
    [SerializeField] GameObject pauseMenu;
    InputAction pause;
    PlayerMovement playerController;

    readonly string channelName = "Game";

    private void Start()
    {
        pauseMenu.SetActive(false);
        InitializeAsync();
    }

    async void InitializeAsync()
    {
       // await UnityServices.InitializeAsync();
        //await AuthenticationService.Instance.SignInAnonymouslyAsync();

        await VivoxService.Instance.InitializeAsync();
    }

 

    async void FirstJoinChat()
    {
        Debug.Log("Joining CHat");
        //await VivoxService.Instance.LeaveAllChannelsAsync();

        Debug.Log("Joining CHat1");
        ChannelOptions channelOptions = new ChannelOptions();
        channelOptions.MakeActiveChannelUponJoining = true;
        await VivoxService.Instance.JoinGroupChannelAsync(channelName, ChatCapability.TextAndAudio, channelOptions);

        Debug.Log("Joining CHa2t");
        VivoxService.Instance.UnmuteInputDevice();
        Debug.Log("Joining CHat3");
    }

    public void HideMenu(ISession s)
    {
        startMenu.SetActive(false);

        FirstJoinChat();
    }

    public async void JoinEchoChannelAsync()
    {
        await VivoxService.Instance.JoinEchoChannelAsync(channelName, ChatCapability.TextAndAudio);
    }

    public async void QuitGame()
    {
        await VivoxService.Instance.LogoutAsync();
        Application.Quit();
    }

    public void SetPauseInput(PlayerInput playerInput, PlayerMovement player)
    {
        playerController = player;
        pause = playerInput.actions?["Pause"];
        // Enable either the whole map or the single action
        if (!pause.actionMap.enabled) pause.actionMap.Enable();
        if (!pause.enabled) pause.Enable();
        pause.performed += Pause;
    }

    public void DisablePauseInput()
    {
        if (pause != null)
            pause.performed -= Pause;
    }

    void Pause(InputAction.CallbackContext ctx)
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
}
