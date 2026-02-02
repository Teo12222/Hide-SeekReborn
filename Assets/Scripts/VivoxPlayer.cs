
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Vivox;
using Unity.VisualScripting.Antlr3.Runtime.Tree;
using UnityEngine;

public class VivoxPlayer : NetworkBehaviour
{
    [Header("References")]
    [SerializeField] private GameObject playerHead; // listener/speaker origin for the local player

    private Vector3 _lastPlayerHeadPos;
    private float _nextPosUpdate;
    private int _clientID;
    private bool _loginInProgress;
    bool tried = false;

    private const string ChannelName = "Game";
    private bool _channelReady; // becomes true only after we KNOW the channel is joined

    // Provide sane 3D properties
    private Channel3DProperties _player3Dproperties = new Channel3DProperties();

    private void OnEnable()
    {
        // Subscribe before actions that may trigger events
        VivoxService.Instance.LoggedIn += OnLoggedIn;
        VivoxService.Instance.LoggedOut += OnLoggedOut;

        // If your wrapper exposes it, subscribe to a channel-joined event.
        // Different wrappers have different names; adjust to your SDK version.
        // Example (pseudo):
         VivoxService.Instance.ChannelJoined += OnChannelJoined;
    }

    void OnChannelJoined(string channel)
    {
        if (channel == ChannelName) 
            _channelReady = true;
    }

    private void OnDisable()
    {
        VivoxService.Instance.LoggedIn -= OnLoggedIn;
        VivoxService.Instance.LoggedOut -= OnLoggedOut;
        VivoxService.Instance.ChannelJoined -= OnChannelJoined;
    }

    public override async void OnNetworkSpawn()
    {
        if (!IsOwner || !IsClient) return;

        // Ensure playerHead is assigned
        if (playerHead == null)
        {
            Debug.LogError("Vivox: playerHead is not assigned.");
            return;
        }

        // Initialize the full stack in sequence
        await InitializeAllAsync();

        // After full init, login to Vivox and join
        await LogInToVivoxAndJoinAsync();
    }

    private async Task InitializeAllAsync()
    {
        // 1) UGS Core
        if (UnityServices.State != ServicesInitializationState.Initialized)
        {
            await UnityServices.InitializeAsync();
        }

        // 2) UGS Authentication (strongly recommended with VivoxService wrapper)
        if (!AuthenticationService.Instance.IsSignedIn)
        {
            await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        // 3) Vivox Service
        if (VivoxService.Instance.InitializationState == VivoxInitializationState.Uninitialized)
        {
            await VivoxService.Instance.InitializeAsync();
            Debug.Log("Vivox: Initialize successful");
            if (VivoxService.Instance.InitializationState == VivoxInitializationState.Failed)
                Debug.Log("Vivox: intializefailed");
        }
    }

    public async Task LogInToVivoxAndJoinAsync()
    {
        if (tried) return;
        tried = true;
        _clientID = (int)NetworkManager.Singleton.LocalClientId;

        var options = new LoginOptions
        {
            DisplayName = $"Client{_clientID}",
            EnableTTS = true
        };

        if (!VivoxService.Instance.IsLoggedIn && !_loginInProgress)
        {
            _loginInProgress = true;
            try
            {
                await VivoxService.Instance.LoginAsync(options);
            }
            finally
            {
                _loginInProgress = false;
            }
        }

        if (!VivoxService.Instance.IsLoggedIn)
        {
            Debug.LogError("Vivox: Login failed or was cancelled.");
            return;
        }

        await Join3DChannelAsync(ChannelName, _player3Dproperties);
        Debug.Log("Vivox: Channel ready for 3D updates");
    }


    private async Task Join3DChannelAsync(string channel, Channel3DProperties props)
    {
        // Some wrappers return when the join starts, not when fully joined.
        // If your wrapper exposes a task that completes after join, this await is enough.
        // Otherwise, await here and also set _channelReady in an event like OnChannelJoined.
        await VivoxService.Instance.JoinPositionalChannelAsync(channel, ChatCapability.AudioOnly, props);
        Debug.Log($"Vivox: Join requested for 3D channel '{channel}'");
    }

    private void Update()
    {
        if (!IsOwner || !IsClient || !_channelReady) return;

        if (Time.time > _nextPosUpdate)
        {
            UpdatePlayer3DPos();
            _nextPosUpdate = Time.time + 0.3f; // ensure absolute time advance
        }
    }

    private void UpdatePlayer3DPos()
    {
        if (playerHead == null) return;

        // Important: Only call after channel is confirmed joined (_channelReady == true)
        VivoxService.Instance.Set3DPosition(playerHead, ChannelName);

        var pos = playerHead.transform.position;
        if (pos != _lastPlayerHeadPos)
        {
            _lastPlayerHeadPos = pos;
        }
    }

    private void OnLoggedIn()
    {
        if (VivoxService.Instance.IsLoggedIn)
            Debug.Log($"Vivox: Client {_clientID} login successful");
        else
            Debug.LogError("Vivox: Login event fired but IsLoggedIn is false");
    }


    private async void OnLoggedOut()
    {
        _channelReady = false;
        await VivoxService.Instance.LeaveAllChannelsAsync(); // safe cleanup
        Debug.Log("Vivox: Left all channels");
        // DO NOT call LogoutAsync() here; you're already logged out.
        Debug.Log("Vivox: Logged out (event)");
    }


    public override async void OnNetworkDespawn()
    {
        if (!IsOwner || !IsClient) return;
        _channelReady = false;
        await VivoxService.Instance.LeaveAllChannelsAsync();
        if (VivoxService.Instance.IsLoggedIn)
            await VivoxService.Instance.LogoutAsync();
    }
}
