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
        private Transform _guardMount;
        private Quaternion _gripAxes;
        private Vector3 _guardAngles;

        public void SetGuardRotation(Vector3 angles)
        {
            if (_guardMount == null || _guardAngles == angles) return;
            // Convert from the authored grip axes to slot space without editing the model.
            _guardMount.localRotation = angles == Vector3.zero ? Quaternion.identity :
                _gripAxes * Quaternion.Euler(angles) * Quaternion.Inverse(_gripAxes);
            _guardAngles = angles;
        }

        public void UnloadWeapon()
        {
            if(currentWeaponModel != null)
            {
                currentWeaponModel.SetActive(false);
            }
        }

        public void UnloadWeaponAndDestroy()
        {
            SetGuardRotation(Vector3.zero);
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

            Transform mount = GetMount(weaponItem.isShield);
            if ((isRightHandSlot || isLeftHandSlot) && !weaponItem.isShield && !weaponItem.isUnarmed)
            {
                // Keep the shared slot at rest for shields and inventory previews.
                if (_guardMount == null)
                {
                    _guardMount = new GameObject("Guard Mount").transform;
                    _guardMount.SetParent(mount, false);
                }
                mount = _guardMount;
                Transform pivot = weaponItem.modelPrefab.transform.Find("WeaponPivot");
                _gripAxes = pivot != null ? pivot.localRotation : Quaternion.identity;
            }
            currentWeaponModel = Instantiate(weaponItem.modelPrefab, mount, false);
            ResetModelTransform(currentWeaponModel.transform);
        }
    }
}
