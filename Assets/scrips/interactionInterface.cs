using UnityEngine;

public interface Iinteractable
{
    //void interaction();
    void interaction(GameObject ownerI, Transform gunPosI, Transform gunAimPosI, Transform ownerCameraPos, GameObject leftArmRig, GameObject rightArmRig, GameObject armParent);
}
