using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class textboxanimationscrip : MonoBehaviour
{
    private TextMeshProUGUI waow;
    private TMP_InputField shlap;
    // Start is called before the first frame update
    void Start()
    {
        waow = this.GetComponent<TextMeshProUGUI>();
        StartCoroutine(anime());
        shlap = this.gameObject.GetComponentInParent<TMP_InputField>();
    }

    // Update is called once per frame
    void Update()
    {
        
    }


    IEnumerator anime()
    {
        waow.text = "";
        yield return new WaitForSeconds(0.84f);
        waow.text = "_";
        yield return new WaitForSeconds(0.84f);
        StartCoroutine(anime());
    }
}
