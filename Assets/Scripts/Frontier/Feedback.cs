using System;
using UnityEngine;
using Gameplay.Systems;
using UI;

namespace NTO.Frontier
{
    // Use existing pooled AudioSources with their output mixer set in the Inspector.
    public sealed class Feedback : MonoBehaviour
    {
        public FrontierWorld world;
        public Drill drill;
        public AudioSource[] voices;
        public AudioClip[] clips = new AudioClip[Enum.GetValues(typeof(Cue)).Length];
        [Range(0,1)] public float volume=.38f;
        [Min(2)] public float commentInterval=25;
        private readonly float[] next = new float[Enum.GetValues(typeof(Cue)).Length];
        private float speakAfter;
        private int variant;

        private void OnEnable() { if (world) world.Signal += Play; }
        private void OnDisable() { if (world) world.Signal -= Play; }

        private void Play(Cue cue, Vector3 pos)
        {
            int index=(int)cue;
            if (next[index]>Time.time) return;
            next[index]=Time.time+.18f;
            if (index<clips.Length && clips[index] && voices!=null)
            {
                foreach (var source in voices)
                {
                    if (!source || source.isPlaying) continue;
                    source.transform.position=pos;
                    source.pitch=UnityEngine.Random.Range(.96f,1.04f);
                    source.PlayOneShot(clips[index],volume*SoundManager.EffectsLevel);
                    break;
                }
            }
            if (world.story || world.menu || Time.time<speakAfter || !AIAssistant.Instance) return;
            var loc=LocalizationManager.LocalizationManager.Instance;
            if (!loc) return;
            bool ru=loc.GetCurrentLanguage().StartsWith("ru",StringComparison.OrdinalIgnoreCase);
            string text=cue switch
            {
                Cue.Perfect when variant%2==0 => ru?"Идеально! Ни одного промаха.":"Perfect! You didn't miss once.",
                Cue.Perfect => ru?"Чистая работа!":"Nicely done!",
                Cue.Critical when UnityEngine.Random.value < .25f => ru?"Точно в точку!":"Right on target!",
                Cue.Warning => ru?"Мультитул нагревается.":"The multitool's getting hot.",
                Cue.Overheat => ru?"Дай ему остыть.":"Let it cool down.",
                Cue.Arrive => ru?"Перемещение завершено.":"Transfer complete.",
                Cue.Deposit when variant%2==0 => ru?"Здесь стоит задержаться.":"Worth stopping here.",
                Cue.Deposit => ru?"Здесь целая залежь!":"There's a whole deposit here!",
                Cue.Meteor => ru?"Смотри, метеорит!":"Look, a meteor!",
                Cue.Storm => ru?"Песчаная буря на подходе.":"Sandstorm approaching.",
                Cue.Clear => ru?"Буря стихла. Проверим, что открыл песок?":"Storm's over. Let's see what the wind uncovered.",
                Cue.Unload => ru?"Доставка на склад завершена.":"Cargo delivered to storage.",
                _ => null
            };
            if (text==null) return;
            variant++;
            speakAfter=Time.time+commentInterval;
            AIAssistant.Instance.Speak(text);
        }

#if UNITY_EDITOR
        [ContextMenu("Assign NTO library")]
        private void Assign()
        {
            UnityEditor.Undo.RecordObject(this,"Assign Frontier sound cues");
            Array.Resize(ref clips,Enum.GetValues(typeof(Cue)).Length);
            for (int i=0;i<clips.Length;i++)
                if (!clips[i]) clips[i]=Library((Cue)i);
            if (drill && drill.motor)
            {
                UnityEditor.Undo.RecordObject(drill.motor,"Assign drill loop");
                drill.motor.clip=UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/general_vacuum_sound.mp3");
                UnityEditor.EditorUtility.SetDirty(drill.motor);
            }
            UnityEditor.EditorUtility.SetDirty(this);
        }

        public static AudioClip Library(Cue cue)
        {
            string path=cue switch
            {
                Cue.Critical => "Clicks/Click_Pitched_Up",
                Cue.Perfect => "Tone1/Major/Tone1A_MajorTriadUp",
                Cue.Warning => "Tone1/Major/Tone1B_MajorThirdDown",
                Cue.Overheat => "Glitches/Glitch_10",
                Cue.Ready => "Tone1/Major/Tone1B_MajorThirdUp",
                Cue.Charge => "Rings/Reverse_Ring",
                Cue.Cancel => "Clicks/Click_Low",
                Cue.Depart => "Rings/Reverse_Ring_2_Low",
                Cue.Arrive => "Rings/Ring_Pitched_Up",
                Cue.Deposit => "Tone1/Major/Tone1C_MajorThirdUp",
                Cue.Meteor => "Rings/Reverse_Ring_Very_Low",
                Cue.Impact => "Glitches/Glitch_12",
                Cue.Storm => "Rings/Reverse_Ring_2_Very_Low",
                Cue.Clear => "Tone1/Major/Tone1A_MajorThirdUp",
                Cue.Mining => "Clicks/Click_2",
                Cue.Load => "Click Combos/Click_Combo_2_Low",
                Cue.Unload => "Click Combos/Click_Combo_2_High",
                Cue.Enemy => "Glitches/Glitch_13",
                Cue.Attack => "Glitches/Glitch_11",
                Cue.Hurt => "Glitches/Glitch_1",
                Cue.Defeat => "Rings/Ring_Pitched_Down",
                _ => "Clicks/Click_1"
            };
            return UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/SCI-FI_UI_SFX_PACK/"+path+".wav");
        }
#endif
    }
}
