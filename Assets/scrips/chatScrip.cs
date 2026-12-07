using System.Collections;
using System.Drawing;
using System.Linq;
using TMPro;
using Unity.Netcode;
using Unity.Services.Authentication;
using UnityEngine;

public class chatScrip : NetworkBehaviour
{
    int maxMessages = 10;
    public string[] messages;
    [SerializeField] TMP_Text chatBoxText;
    [SerializeField] TMP_InputField textInput;
    serverManager serverInstance;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
    }

    public override void OnNetworkSpawn()
    {
        DontDestroyOnLoad(this);
        if (IsHost)
        {
            serverInstance = FindAnyObjectByType<serverManager>();
            createMessageListRpc();
        }

        StartCoroutine(setTextBoxes());
        

    }
    // Update is called once per frame
    void Update()
    {
        
    }

    private IEnumerator setTextBoxes()
    {
        Debug.Log("finding text objects..");
        yield return new WaitForSeconds(2.0f);
        
        foreach (var textbox in NetworkManager.Singleton.SpawnManager.GetLocalPlayerObject().GetComponentsInChildren<TMP_Text>())
        {
            if (textbox.CompareTag("chatBoxText"))
            {
                chatBoxText = textbox;
            }
        }
        textInput = NetworkManager.Singleton.SpawnManager.GetLocalPlayerObject().GetComponentInChildren<TMP_InputField>();

    }



    [Rpc(SendTo.Server,InvokePermission = RpcInvokePermission.Server)]
    void createMessageListRpc()
    {
        messages = new string[maxMessages];
    }



    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void sendMessageRpc(string message, RpcParams rpcParams = default)
    {
        Debug.Log($"senderID: {rpcParams.Receive.SenderClientId}, {serverInstance.name}");
        string name = serverInstance.players[rpcParams.Receive.SenderClientId].name;
        UnityEngine.Color colour = serverInstance.players[rpcParams.Receive.SenderClientId].Colour;

        string newColour = ColorUtility.ToHtmlStringRGB(colour);
        Debug.Log(message);
        if (message == null || message.Length <= 1 || message.Length >= 20) { return; }

        int messageCount = messages.Count(s => s != null);

        Debug.Log($"message arr length: {messages.Count(s => s != null)}");
        if (messageCount >= maxMessages)
        {
            moveMessagesBack();

            messages[maxMessages-1] = $"<color={newColour}>{name}: <color=#ffffff>{message}";
        }
        else
        {
            messages[messageCount] = $"<color=#{newColour}>{name}: <color=#ffffff>{message}";
        }
        //for (int i = 0; i < messages.Count(s => s != null); i++)
        //{
        //Debug.Log($"message list: {messages}");
        //}
        string tempMessage = null;

        for (int i = 0; i < messageCount + 1; i++)
        {
            tempMessage += $"{messages[i]} \n";
        }
        addMessageToChatRpc(tempMessage);
    }

    void moveMessagesBack()
    {
        for (int i = 0; i < maxMessages - 1; i++)
        {
            messages[i] = messages[i + 1];
        }
        messages[maxMessages - 1] = null;
    }

    [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Everyone)]
    void addMessageToChatRpc(string fullMessage)
    {
        Debug.Log("message being added");
        
        chatBoxText.text = fullMessage;
    }

    public void clearTextInput()
    {
        textInput.text = "";
    }
}
