using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BON
{
    public class Spell : Item
    {
        public GameObject spellWarmUpFX;
        public GameObject spellCastFX;
        public string spellAnimation;

        [Header("Spell Cost")]
        public float manaCost;

        [Header("Spell Type")]
        public bool isFaithSpell;
        public bool isMagicSpell;
        public bool isPyroSpell;

        [Header("Spell Description")]
        [TextArea] public string spellDescription;

        public override string Description => !string.IsNullOrWhiteSpace(description) ? description :
            !string.IsNullOrWhiteSpace(spellDescription) ? spellDescription : "Placeholder";

        private void OnEnable() { inventoryCategory = InventoryCategory.Magic; }

        public virtual void AttemptoCastSpell(PlayerAnimatorHandler playerAnimatorHandler, PlayerStats playerStats)
        {
            Debug.Log("You attempt to cast a spell!");
        }

        public virtual void SuccessfullyCastSpell(PlayerAnimatorHandler playerAnimatorHandler, PlayerStats playerStats)
        {
            Debug.Log("You successfully to cast a spell!");
            playerStats.TakeManaDamage(manaCost);
        }
    }
}


