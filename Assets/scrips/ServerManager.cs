using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using TMPro;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Networking.Transport;
using Unity.Networking.Transport.Relay;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;





public class serverManager : NetworkBehaviour
{
    [SerializeField] TextMeshProUGUI joinCodeDisplay;
    [SerializeField] TMP_InputField joinCodeInput;
    //private NetworkManager m_NetworkManager;
    [SerializeField] TMP_InputField usernameInput;
    [SerializeField] TextMeshProUGUI inGameUserList;

    [SerializeField] GameObject startButton;
    [SerializeField] GameObject playerPrefab;
    [SerializeField] GameObject mainMenuHolder;
    [SerializeField] GameObject subMenuHolder;

    public environmentScrip environment;
    public string joinCode;

    private bool gameInProgress;

    [SerializeField] TMP_Text errorMessageText;

    [SerializeField] Transform colourSelection, exampleImage;

    public Color selectedColour = new Color(0, 0, 0);

    public class PlayerData
    {
        public string name;
        public string clientID;
        public Color Colour;
        public int Score;
    }
    [SerializeField] public  Dictionary<ulong, PlayerData> players = new();

    private void Awake()
    {
        //m_NetworkManager = GetComponent<NetworkManager>();
        usernameInput.text = "";
    }

    private async void Start()
    {
        DontDestroyOnLoad(this);
        await UnityServices.InitializeAsync();

        await AuthenticationService.Instance.SignInAnonymouslyAsync();
    }

    private void Update()
    {
        //if (UnityEngine.Input.GetKeyDown(KeyCode.F))
        //{

        //}
    }

    public async void JoinRelay()
    {
        if (!checkValidStart())
        {
            return;
        }
        await StartClientWithRelay(joinCodeInput.text);
        mainMenuHolder.SetActive(false);
        subMenuHolder.SetActive(true);

        await AuthenticationService.Instance.UpdatePlayerNameAsync(usernameInput.text);
        string playerName = AuthenticationService.Instance.PlayerName.Substring(0, AuthenticationService.Instance.PlayerName.Length - 6);
        Debug.Log($"clap {playerName}, {AuthenticationService.Instance.PlayerId}");
        StartCoroutine(addPlayer(playerName));
        
    }

    public async void StartRelay()
    {
        if (!checkValidStart())
        {
            return;
        }

        joinCode = await StartHostWithRelay();
        joinCodeDisplay.text = joinCode;
        mainMenuHolder.SetActive(false);
        startButton.SetActive(true);
        subMenuHolder.SetActive(true);

        string playerName = AuthenticationService.Instance.PlayerName.Substring(0, AuthenticationService.Instance.PlayerName.Length - 6);
        players[NetworkManager.Singleton.LocalClientId] = new PlayerData
        {
            clientID = AuthenticationService.Instance.PlayerId,
            name = playerName,
            Colour = selectedColour,
            Score = 0
        };

        inGameUserList.text += $"\n{players[0].name}";
        Debug.Log($" utter gaming {players[NetworkManager.Singleton.LocalClientId].clientID}");
    }

    private async Task<string> StartHostWithRelay(int maxConnections = 4)
    {
        Allocation allocation = await RelayService.Instance.CreateAllocationAsync(maxConnections);
        var relayServerData = allocation.ToRelayServerData("udp");
        NetworkManager.Singleton.GetComponent<UnityTransport>().SetRelayServerData(relayServerData);
        joinCode = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);
        await AuthenticationService.Instance.UpdatePlayerNameAsync(usernameInput.text);

        return NetworkManager.Singleton.StartHost() ? joinCode : null;
    }

    bool checkValidStart()
    {
        if (usernameInput.text == "" || usernameInput.text == null)
        {

            errorMessageText.color = Color.red;
            errorMessageText.text = "please enter an name";
            return false;
        }
        else if (usernameInput.text.Length < 3 || usernameInput.text.Length > 10)
        {

            errorMessageText.color = Color.red;
            errorMessageText.text = "name must be between 3 and 10 characters long";
            return false;
        }
        else if (selectedColour == new Color(0, 0, 0))
        {

            errorMessageText.color = Color.red;
            errorMessageText.text = "please choose a colour";
            return false;
        }
        else
        {
            errorMessageText.color = Color.green;
            errorMessageText.text = "your did it :)";
            return true;
        }
    }

private async Task<bool> StartClientWithRelay(string joinCode)
    {
        JoinAllocation joinAllocation = await RelayService.Instance.JoinAllocationAsync(joinCode);
        var relayServerData = joinAllocation.ToRelayServerData("udp");
        NetworkManager.Singleton.GetComponent<UnityTransport>().SetRelayServerData((relayServerData));
        mainMenuHolder.SetActive(false);
        subMenuHolder.SetActive(true);

        return !string.IsNullOrEmpty(joinCode) && NetworkManager.Singleton.StartClient();

    }

    IEnumerator addPlayer(string name)
    {
        if (IsServer || IsHost)
        {
            yield return new WaitForSeconds(0.1f);
        }
        else
        {
            yield return new WaitForSeconds(0.5f);
        }

        //askforConnectedClientsServerRpc(input);
        AddUserDataServerRpc(name, selectedColour, AuthenticationService.Instance.PlayerId);
        if (!IsHost && !IsServer)
        {

            checkLobbyStatusServerRpc();
        }
    }


    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void AddUserDataServerRpc(string name, Color colour,string playerId, RpcParams rpcParams = default)
    {
        ulong senderId = rpcParams.Receive.SenderClientId;

        players[senderId] = new PlayerData
        {
            clientID = playerId,
            name = name,
            Colour = colour,
            Score = 0
        };

        Debug.Log($" utter gaming {players[senderId].clientID}, {players[senderId].name}, {players[senderId].Colour}");
        sendPlayerList();
    }

    void sendPlayerList()
    {
        ulong[] ids = players.Keys.ToArray();
        FixedString32Bytes[] names = players.Values.Select(x => new FixedString32Bytes(x.name)).ToArray();
        FixedString32Bytes[] playerIds = players.Values.Select(x => new FixedString32Bytes(x.clientID)).ToArray();
        Color[] colours = players.Values.Select(x => x.Colour).ToArray();

        RebuildPlayerListRpc(ids, names, colours, playerIds);

    }

    [Rpc(SendTo.Everyone)]
    void RebuildPlayerListRpc(ulong[] ids, FixedString32Bytes[] names, Color[] colours, FixedString32Bytes[] playerIds)
    {
        players.Clear();
        
        inGameUserList.text = "";
        for (int i = 0; i < ids.Length; i++)
        {
            players[ids[i]] = new PlayerData
            {
                clientID = playerIds[i].ToString(),
                name = names[i].ToString(),
                Colour = colours[i],
                Score = 0
            };
            inGameUserList.text += $"\n{names[i]}";
        }

    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void checkLobbyStatusServerRpc(RpcParams rpcParams = default)
    {
        checkLobbyStatusClientRpc(gameInProgress, rpcParams.Receive.SenderClientId);
    }

    [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Owner)]
    void checkLobbyStatusClientRpc(bool inProgress, ulong id)
    {
        gameInProgress = inProgress;
        if (gameInProgress)
        {

            spawnNewPlayerRpc(id);
            Debug.Log("gameInProgress :)");
        }
    }


    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void spawnNewPlayerRpc(ulong clientId, RpcParams rpcParams = default)
    {
        Debug.Log($"spawning new player {clientId}");
        GameObject playerInstance = Instantiate(playerPrefab);
        NetworkObject networkObject = playerInstance.GetComponent<NetworkObject>();
        Debug.Log(networkObject);
        networkObject.SpawnAsPlayerObject(clientId);
        SetNamePlatesServerRpc();
    }



    public void callStartGame()
    {
        StartCoroutine(startGame());
    }

    private IEnumerator startGame()
    {
        loadingScene();
        while (SceneManager.GetActiveScene() != SceneManager.GetSceneByName("OutdoorsScene"))
        {
            yield return new WaitForEndOfFrame();
        }
        environment = FindAnyObjectByType<environmentScrip>();
        spawnDudesServerRpc();

    }

    [ServerRpc]
    void spawnDudesServerRpc()
    {
        int i = 0;
        foreach (var client in NetworkManager.Singleton.ConnectedClients)
        {
            Debug.Log($"players: {NetworkManager.Singleton.ConnectedClients.Count}");
            
            GameObject playerInstance = Instantiate(playerPrefab);
            NetworkObject networkObject = playerInstance.GetComponent<NetworkObject>();
            Debug.Log(networkObject);
            networkObject.SpawnAsPlayerObject(client.Key);


            Debug.Log($" what poppin {/*NetworkManager.Singleton */players[OwnerClientId].name /*transform.GetChild(0).GetComponentInChildren<TMP_Text>().text*/}");
            i++;
        }
        gameInProgress = true;
        SetNamePlatesServerRpc();
    }

    [Rpc(SendTo.Server,InvokePermission = RpcInvokePermission.Everyone)]
    public void addScoreRpc(ulong playerID)
    {
        players[playerID].Score++;
        Debug.Log($"{players[playerID].name}'s score: {players[playerID].Score}");
    }



    IEnumerator SetNamePlateCaller()
    {
        yield return new WaitForSeconds(3);
        
    }

    [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Everyone)]
    void SetNamePlatesServerRpc()
    {
        int i = 0;
        foreach (var client in NetworkManager.Singleton.ConnectedClients)
        {
            Debug.Log($"setting name plates for: {players[client.Key].name}");
            try
            {

                client.Value.PlayerObject.transform.GetComponentInChildren<TMP_Text>().text = players[client.Key].name;
                client.Value.PlayerObject.transform.GetComponentInChildren<TMP_Text>().color = players[client.Key].Colour;
            }
            catch (NullReferenceException) { }
            i++;
        }
    }


    private void loadingScene()
    {
        NetworkManager.SceneManager.LoadScene("OutdoorsScene",LoadSceneMode.Single);
    }

    public void selectOrange()
    {
        selectedColour = colourSelection.GetChild(0).transform.GetComponent<Button>().colors.normalColor;
        exampleImage.GetComponent<UnityEngine.UI.Image>().color = selectedColour;
    }
    public void selectPurple()
    {
        selectedColour = colourSelection.GetChild(1).transform.GetComponent<Button>().colors.normalColor;
        exampleImage.GetComponent<UnityEngine.UI.Image>().color = selectedColour;
    }
    public void selectCyan()
    {
        selectedColour = colourSelection.GetChild(2).transform.GetComponent<Button>().colors.normalColor;
        exampleImage.GetComponent<UnityEngine.UI.Image>().color = selectedColour;
    }
    public void selectGreen()
    {
        selectedColour = colourSelection.GetChild(3).transform.GetComponent<Button>().colors.normalColor;
        exampleImage.GetComponent<UnityEngine.UI.Image>().color = selectedColour;
    }


}
