using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BON
{
    public class CharacterAnimatorHandler : MonoBehaviour
    {
        public Animator animator;
        public bool canRotate;

        public virtual void PlayTargetAnimation(string targetAnim, bool isInteracting, bool canRotate = false, float transitionDuration = 0.2f, float normalizedTimeOffset = float.NegativeInfinity)
        {
            animator.applyRootMotion = isInteracting;
            animator.SetBool("canRotate", canRotate);
            animator.SetBool("isInteracting", isInteracting);
            animator.CrossFade(targetAnim, transitionDuration, -1, normalizedTimeOffset);
        }

        public virtual void CanRotate(AnimationEvent evt)
        {
            animator.SetBool("canRotate", true);
        }

        public virtual void StopRotation(AnimationEvent evt)
        {
            animator.SetBool("canRotate", false); ;
        }

        public virtual void TakeCriticalDamageAnimationEvent()
        {
            // Check children
        }
    }
}