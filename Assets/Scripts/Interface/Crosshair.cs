using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BON
{
    public class Crosshair : MonoBehaviour
    {
        public Image icon;

        private void Start()
        {
            // Always shown - attacks and spells turn the player toward it
            icon.gameObject.SetActive(true);
        }
    }
}

