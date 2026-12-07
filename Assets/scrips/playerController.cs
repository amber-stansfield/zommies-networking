using Mono.Cecil.Cil;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Security;
using TMPro;
using Unity.Mathematics;
using Unity.Netcode;
using Unity.Services.Authentication;
using Unity.VisualScripting;
using UnityEditor.PackageManager;
using UnityEditor.ShaderGraph;
using UnityEngine;
using UnityEngine.Animations.Rigging;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.SocialPlatforms.Impl;
using UnityEngine.UI;
using UnityEngine.UIElements;

public class playerGamer : NetworkBehaviour
{

    Vector2 move;

    [SerializeField] float defaultMoveSpeed, maxSpeed, sprintMult, crouchMult, iFrames, regenDelay, defaultRegenDelay, respawnTime,
    defaultStamina, recoveryCoolDown, cameraBobSpeed, cameraBobAmplitude, health, timeSinceLastDamage;



    [SerializeField] KeyCode forward, backward, left, right, sprint, crouch, jump, openChat, openGameMenu;
    [SerializeField] int startingHealth;
    [SerializeField] Transform cameraPos, CameraGunPos;
    [SerializeField] bool crouchPressed, isVulerable;
    [SerializeField] UnityEngine.UI.Image healthOverlayImage, sliderFillImage;

    [SerializeField] GameObject leftArmRig, rightArmRig, armParent, mainUI, gameMenu, deadText;


    ulong lastPlayerToDealDamage = 0;

    [SerializeField] Transform defaultLeftArmTarget, defaultRightArmTarget;

    [SerializeField] float regenSpeed;
    UnityEngine.UI.Slider slider;

    [SerializeField] TMP_Text joinCodeText;
    [SerializeField] TMP_Text scoreBoard;

    public bool down, movementEnabled;

    private float startingTransformHeight, startingControllerRadius, startingControllerHeight, moveSpeed,
    gravityMagnitude = -3f, staminaTime, timeSinceLastSprant, cameraBobOffset, regenVelocity = 0;

    private bool recovering, Grounded, isSprinting, sprintPressed, jumpPressed, badRecovering;

    private Vector3 startingCameraLocalPos, playerVelocity;

    private serverManager server; 

    private GameObject tempHit;

    private GameObject heldItem;
    [SerializeField] Transform cameraGuy;

    bool[] axisPriority = new bool[4];

    CharacterController controller;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        health = startingHealth;

        regenDelay = defaultRegenDelay;
        staminaTime = defaultStamina;
        movementEnabled = true;
        controller = GetComponent<CharacterController>();
        startingControllerHeight = controller.height;
        startingControllerRadius = controller.radius;
        startingTransformHeight = transform.localScale.y;

        if (!IsOwner)
        {
            return;
        }

        cameraGuy.gameObject.SetActive(true);


        slider = cameraGuy.GetComponentInChildren<UnityEngine.UI.Slider>();

        startingCameraLocalPos = cameraPos.localPosition;



    }

    public override void OnNetworkSpawn()
    {
        server = FindAnyObjectByType<serverManager>();

        if (IsOwner)
        {
            cameraGuy.gameObject.SetActive(true);
            this.GetComponent<MeshRenderer>().enabled = false;
            setJoinCodeTextRpc();
            updateScoreBoardServerRpc();
        }
        else
        {
            cameraGuy.gameObject.GetComponent<AudioListener>().enabled = false;
            cameraGuy.gameObject.SetActive(false);
        }
    }
    // Update is called once per frame
    void Update()
    {
        controller.Move(new Vector3(0, gravityMagnitude * Time.deltaTime, 0));
        if (!IsOwner) { return; }
        healthUpdate();
        if (Input.GetKeyDown(openChat))
        {
            Debug.Log("chat opened");
            if (UnityEngine.Cursor.visible)
            {
                movementEnabled = true;
                UnityEngine.Cursor.visible = false;
                UnityEngine.Cursor.lockState = CursorLockMode.Locked;
            }
            else
            {
                movementEnabled = false;
                UnityEngine.Cursor.visible = true;
                UnityEngine.Cursor.lockState = CursorLockMode.Confined;
            }

        }

        if (Input.GetKey(openGameMenu))
        {
            mainUI.gameObject.SetActive(false);
            gameMenu.gameObject.SetActive(true);
        }
        else
        {
            mainUI.gameObject.SetActive(true);
            gameMenu.gameObject.SetActive(false);
        }

        if (movementEnabled)
        {
            processInput();
            movement();
            
        }

    }

    private void FixedUpdate()
    {
        updateScoreBoardServerRpc();
    }

    private void OnDisconnectedFromServer()
    {
        SceneManager.LoadScene(0);
    }

    public void callDisconnect()
    {
        disconnectPlayerServerRpc(NetworkManager.Singleton.LocalClientId);
    }

    [ServerRpc]
    void disconnectPlayerServerRpc(ulong id)
    {
        NetworkManager.Singleton.DisconnectClient(id);
        SceneManager.LoadScene(0);
    }

    [Rpc(SendTo.Server,InvokePermission = RpcInvokePermission.Everyone)]
    void setJoinCodeTextRpc()
    {
        string temp = server.joinCode.ToString();
        joinCodeText.text = temp;
        setJoinCodeTextClientRpc(temp);
    }
    [ClientRpc]
    void setJoinCodeTextClientRpc(string code)
    {
        joinCodeText.text = code;
    }


    protected bool OnIsServerAuthoritative()
    {
        return false;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    void updateScoreBoardServerRpc()
    {
        int i = 0;
        string tempText = "";
        foreach (var client in NetworkManager.Singleton.ConnectedClients)
        {
            string name = server.players[client.Key].name;
            int score = server.players[client.Key].Score;
            tempText += $"{name}:       {score}\n";
            Debug.Log($"{name}: {score}");
            
            i++;
        }
        updateScoreBoardClientRpc(tempText);
        scoreBoard.text = tempText;
    }

    [ClientRpc]
    void updateScoreBoardClientRpc(string text)
    {
        scoreBoard.text = text;
    }


    void healthUpdate()
    {

        timeSinceLastDamage += Time.deltaTime;
        if (health < startingHealth && timeSinceLastDamage > regenDelay)
        {
            float healthIntermediate = Mathf.SmoothDamp(health, startingHealth,ref regenVelocity,regenSpeed);

            health = healthIntermediate;
        }


        if (health > 148) { health = 150; }

        float alpha = Mathf.Abs((health / (float)startingHealth)-1);
        healthOverlayImage.color = new Color(255, 255, 255,alpha);

        if (health <= 0 && !down)
        {
            downedRpc();
            server.addScoreRpc(lastPlayerToDealDamage);
            
        }
    }


    [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Everyone)]
    void downedRpc()
    {
        down = true;
        movementEnabled = false;

        if (heldItem != null)
        {
            dropItemServerRpc();
        }
        regenDelay = Mathf.Infinity;
        if (IsOwner)
        {
            slider.transform.gameObject.SetActive(false);
            deadText.SetActive(true);
        }
        
        foreach (var mat in this.GetComponentsInChildren<MeshRenderer>())
        {
            try
            {
                mat.material.SetFloat("_downState", 1.0f);
                break;
            }
            catch
            {

            }
        }

        controller.height = startingControllerHeight / 3;
        controller.radius = startingControllerRadius * 2;
        controller.center = new Vector3(0,-0.9f,0);
        transform.localScale = new Vector3(transform.localScale.x, startingTransformHeight / 4, transform.localScale.z);
        StartCoroutine(respawnTimer());
    }

    public void damage(int damage, float invulnTime,ulong playerID)
    {
        if (isVulerable)
        {
            setLastPlayerToDealDamageRpc(playerID);
            iFrames = invulnTime;
            isVulerable = false;
            health -= damage;
            timeSinceLastDamage = 0;
            Invoke(nameof(resetVulnerability),iFrames);
        }

    }

    [Rpc(SendTo.Server,InvokePermission = RpcInvokePermission.Everyone)]
    void setLastPlayerToDealDamageRpc(ulong playerID)
    {
        lastPlayerToDealDamage = playerID;
    }


    public void damage(int damage, float invulnTime)
    {
        if (isVulerable)
        {

            iFrames = invulnTime;
            isVulerable = false;
            health -= damage;
            timeSinceLastDamage = 0;
            Invoke(nameof(resetVulnerability), iFrames);
            //StartCoroutine(resetVulnerability());
        }

    }

    void respawn()
    {

        health = startingHealth;
        regenDelay = defaultRegenDelay;

        foreach (var mat in this.GetComponentsInChildren<MeshRenderer>())
        {
            try
            {
                mat.material.SetFloat("_downState", 0.0f);
                break;
            }
            catch
            {

            }
        }


        controller.height = startingControllerHeight;
        controller.radius = startingControllerRadius;
        controller.center = new Vector3(0,0,0);
        transform.localScale = new Vector3(transform.localScale.x, startingTransformHeight, transform.localScale.z);

        if (IsOwner)
        {
            slider.transform.gameObject.SetActive(true);
            deadText.SetActive(false);
        }

        down = false;
        movementEnabled = true;
        respawnPlayerServerRpc();


    }


    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void respawnPlayerServerRpc(RpcParams rpcParams = default)
    {
        ulong player = rpcParams.Receive.SenderClientId;
        Vector3 pos = server.environment.spawnPoints[UnityEngine.Random.Range(0, 4)].transform.position;
        Vector3 newPos = pos - transform.position;
        newPos.y = 0;

        controller.SimpleMove(newPos);
        respawnPlayerClientRpc(newPos);

    }

    [ClientRpc]
    void respawnPlayerClientRpc(Vector3 newPos)
    {
        controller.Move(newPos);

    }

    IEnumerator respawnTimer()
    {
        yield return new WaitForSeconds(respawnTime);
        respawn();
    }

    void resetVulnerability()
    {
        isVulerable = true;
    }


    void movement()
    {
        Grounded = controller.isGrounded;

        cameraBob();

        crouchFunc();

        sprintCheck();

        if (Grounded && jumpPressed) { }

        if (isSprinting) { moveSpeed = defaultMoveSpeed * sprintMult; }
        else if (crouchPressed) { moveSpeed = defaultMoveSpeed * crouchMult; }
        else { moveSpeed = defaultMoveSpeed; }

        Vector3 movement = transform.right *move.x + transform.forward *move.y;



        movement.Normalize();


        playerVelocity.y += gravityMagnitude * Time.deltaTime;

        controller.Move(movement * moveSpeed * Time.deltaTime);

        //controller.Move(playerVelocity * Time.deltaTime);

    }

    void crouchFunc()
    {
        if (crouchPressed)
        {

            transform.localScale = new Vector3(transform.localScale.x, startingTransformHeight / 2, transform.localScale.z);
            controller.height = startingControllerHeight / 2;
        }
        else
        {
            transform.localScale = new Vector3(transform.localScale.x, startingTransformHeight, transform.localScale.z);
            controller.height = startingControllerHeight;
        }
    }

    void cameraBob()
    {
        if (controller.velocity != Vector3.zero)
        {


            cameraBobOffset =  math.remap(1, -1, cameraBobAmplitude, -cameraBobAmplitude, Mathf.Sin(Time.time * cameraBobSpeed * moveSpeed));
            cameraPos.localPosition = new Vector3(cameraPos.localPosition.x, cameraPos.localPosition.y + cameraBobOffset, cameraPos.localPosition.z);

        }
        else
        {
            cameraBobOffset = Mathf.Lerp(cameraPos.localPosition.y, startingCameraLocalPos.y,0.3f);
            cameraPos.localPosition = new Vector3(cameraPos.localPosition.x, cameraBobOffset, cameraPos.localPosition.z);

        }

    }



    void sprintCheck()
    {

        slider.value = staminaTime / defaultStamina;

        if (badRecovering)
        {
            sliderFillImage.color = Color.mediumVioletRed;
        }
        else if (slider.value < 0.3f)
        {
            sliderFillImage.color = Color.orange;
        }
        
        else
        {
            sliderFillImage.color = Color.green;
        }

        if (sprintPressed && staminaTime > 0.1f && !recovering && !badRecovering && move.y == 1 && !crouchPressed)
        {
            timeSinceLastSprant = 0;
            isSprinting = true;
            staminaTime -= Time.deltaTime;
        }
        else
        {
            isSprinting = false;
            timeSinceLastSprant += Time.deltaTime;
            if (timeSinceLastSprant > recoveryCoolDown) { recovering = true; }
        }

        if (staminaTime < 0.1f)
        {
            badRecovering = true;
        }
        else if (staminaTime > 2)
        {
            badRecovering = false;
        }

        if ((recovering && staminaTime < 2) || ((timeSinceLastSprant > recoveryCoolDown) && staminaTime <= defaultStamina))
        {
            staminaTime += Time.deltaTime;
        }

        if ((timeSinceLastSprant > recoveryCoolDown))
        {
            recovering = false;
        }

    }

    void processInput()
    {

        crouchPressed = (Input.GetKey(crouch)) ? true : false;

        sprintPressed = (Input.GetKey(sprint)) ? true : false;

        jumpPressed = (Input.GetKey(jump)) ? true : false;


        // logs the direction of the last direction button that was pressed, so that the player can override a movement by pressing the opposite key
        if (Input.GetKeyDown(forward))
        {
            axisPriority[0] = true;

            axisPriority[1] = false;
        }
        else if (Input.GetKeyDown(backward))
        {
            axisPriority[1] = true;
            axisPriority[0] = false;
        }

        if (Input.GetKeyDown(right))
        {
            axisPriority[2] = true;
            axisPriority[3] = false;
        }
        else if (Input.GetKeyDown(left))
        {
            axisPriority[3] = true;
            axisPriority[2] = false;
        }


        // if opposing directions are both pressed prioritise the newest input
        if ((Input.GetKey(forward) && !Input.GetKey(backward)) || (Input.GetKey(forward) && Input.GetKey(backward) && axisPriority[0]))
        {
            move.y = 1;
        }
        else if ((Input.GetKey(backward) && !Input.GetKey(forward)) || (Input.GetKey(forward) && Input.GetKey(backward) && axisPriority[1]))
        {
            move.y = -1;
        }
        else
        {
            move.y = 0;
        }


        // if opposing directions are both pressed prioritise the newest input
        if ((Input.GetKey(right) && !Input.GetKey(left)) || (Input.GetKey(right) && Input.GetKey(left) && axisPriority[2]))
        {
            move.x = 1;
        }
        else if ((Input.GetKey(left) && !Input.GetKey(right) || (Input.GetKey(left) && Input.GetKey(right) && axisPriority[3])))
        {
            move.x = -1;
        }
        else
        {
            move.x = 0;
        }

        if (Input.GetKey(KeyCode.E) && heldItem == null)
        {
            pickUpItemServerRpc(cameraPos.position, cameraPos.forward);

        }

        if (Input.GetKeyDown(KeyCode.G) && heldItem != null && !heldItem.transform.GetChild(0).GetComponent<gun>().isAnimating)
        {
            dropItemServerRpc();
        }
    }

    [Rpc(SendTo.Everyone,InvokePermission = RpcInvokePermission.Everyone)]
    void pickUpItemServerRpc(Vector3 camPos,Vector3 camForward)
    {
        Debug.DrawRay(camPos, cameraPos.forward, Color.red);
        RaycastHit hit;
        if (Physics.Raycast(camPos, camForward, out hit, 4))
        {
            if (hit.transform.GetComponentInChildren<Iinteractable>() != null && hit.transform.GetComponentInChildren<gun>().owner == null)
            {
                tempHit = hit.transform.gameObject;
                tempHit.transform.GetComponentInChildren<Iinteractable>().interaction(this.gameObject,/* IsOwner ? */cameraPos.GetComponent<camera>().gunPos.transform/* : CameraGunPos*/,
                   cameraPos.GetComponent<camera>().gunAimPos.transform, cameraPos, leftArmRig, rightArmRig, armParent);
                heldItem = tempHit;
            }
        }
    }


    [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Everyone)]
    void dropItemServerRpc()
    {

        heldItem.GetComponentInChildren<gun>().drop();
        heldItem = null;

        leftArmRig.GetComponent<ChainIKConstraint>().data.target = defaultLeftArmTarget;
        rightArmRig.GetComponent<ChainIKConstraint>().data.target = defaultRightArmTarget;


        armParent.gameObject.SetActive(false);
        armParent.gameObject.SetActive(true);
    }


}
