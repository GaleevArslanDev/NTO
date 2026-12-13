using Gameplay.Characters.Enemies;
using Gameplay.Systems;
using UnityEngine;

namespace NTO.Frontier
{
    [RequireComponent(typeof(AudioSource), typeof(Enemy))]
    public sealed class EnemyVoice : MonoBehaviour
    {
        public AudioClip emergence;
        private void OnEnable()
        {
            if (emergence) GetComponent<AudioSource>().PlayOneShot(emergence,.45f*SoundManager.EffectsLevel);
        }
#if UNITY_EDITOR
        private void Reset()
        {
            var enemy = GetComponent<Enemy>();
            if (!enemy) return;
            UnityEditor.Undo.RecordObject(enemy,"Assign beetle sounds");
            if (!enemy.attackSound) enemy.attackSound=Feedback.Library(Cue.Attack);
            if (!enemy.damageSound) enemy.damageSound=Feedback.Library(Cue.Hurt);
            if (!enemy.deathSound) enemy.deathSound=Feedback.Library(Cue.Defeat);
            emergence=Feedback.Library(Cue.Enemy);
            UnityEditor.EditorUtility.SetDirty(enemy);
        }
#endif
    }
}
