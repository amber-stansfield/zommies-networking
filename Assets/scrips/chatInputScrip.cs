using TMPro;
using Unity.Netcode;
using UnityEngine;

public class chatInputScrip : NetworkBehaviour
{
    private TMP_InputField textInput;
    private chatScrip chatScript;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        
    }
    public override void OnNetworkSpawn()
    {
        textInput = this.GetComponentInChildren<TMP_InputField>();
        chatScript = FindAnyObjectByType<chatScrip>();
    }
    // Update is called once per frame
    void Update()
    {
        
    }

    public void clearTextInput()
    {
        textInput.text = "";
    }

    public void callSendMessage(string message)
    {
        chatScript.sendMessageRpc(message);
    }
}
