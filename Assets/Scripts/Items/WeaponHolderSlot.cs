using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BON
{
    public class WeaponHolderSlot : MonoBehaviour
    {
        public Transform parentOverride;
        [SerializeField] private Transform shieldMount;

        public Transform GetMount(bool isShield)
        {
            if (isShield && shieldMount != null) return shieldMount;
            return parentOverride != null ? parentOverride : transform;
        }

        public static void ResetModelTransform(Transform model)
        {
            model.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            model.localScale = Vector3.one;
        }

        public WeaponItem currentWeapon;
        public bool isLeftHandSlot;
        public bool isRightHandSlot;
        #region Create sheath WeaponSlot variables
        public bool isSheathHeavy01;
        public bool isSheathHeavy02;
        public bool isSheathLightRight01;
        public bool isSheathLightRight02;
        public bool isSheathLightLeft01;
        public bool isSheathLightLeft02;
        public bool isSheathShield01;
        public bool isSheathShield02;
        public bool isSheathBow01;
        public bool isSheathBow02;
        public bool isBackSlot;
        #endregion
        public GameObject currentWeaponModel;

        public void UnloadWeapon()
        {
            if(currentWeaponModel != null)
            {
                currentWeaponModel.SetActive(false);
            }
        }

        public void UnloadWeaponAndDestroy()
        {
            if(currentWeaponModel != null)
            {
                currentWeaponModel.SetActive(false);
                Destroy(currentWeaponModel);
                currentWeaponModel = null;
            }
        }

        public void LoadWeaponModel(WeaponItem weaponItem)
        {
            UnloadWeaponAndDestroy();

            if (weaponItem == null || weaponItem.modelPrefab == null)
            {
                UnloadWeapon();
                return;
            }

            currentWeaponModel = Instantiate(weaponItem.modelPrefab, GetMount(weaponItem.isShield), false);
            ResetModelTransform(currentWeaponModel.transform);
        }
    }
}
