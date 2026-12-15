using UnityEngine;
using UnityEngine.AI;

namespace NTO.Frontier
{
    // UV2.x labels the shell, six legs, two pincers, tail and tip on the imported mesh.
    [RequireComponent(typeof(MeshFilter))]
    public sealed class ScorpionMotion : MonoBehaviour
    {
        [Range(0,30)] public float stride = 17;
        [Range(0,25)] public float clawSwing = 8;
        [Range(0,55)] public float tailSwing = 43;
        [Range(.18f,.6f)] public float contactTime = .32f;
        [Range(.1f,.6f)] public float recovery = .36f;

        Mesh mesh;
        Vector3[] rest, points, normals, originalNormals;
        int[] part;
        readonly Vector3[] pivots = new Vector3[11];
        readonly Quaternion[] turns = new Quaternion[11];
        NavMeshAgent agent;
        float phase, walk, attack=-100, hurt=-100;

        void Awake()
        {
            var filter=GetComponent<MeshFilter>();
            if (!filter.sharedMesh || !filter.sharedMesh.isReadable)
            {
                Debug.LogError("Scorpion needs readable AmberScorpion mesh",this);
                enabled=false;
                return;
            }
            mesh=filter.mesh;
            mesh.MarkDynamic();
            rest=mesh.vertices;
            points=new Vector3[rest.Length];
            originalNormals=mesh.normals;
            normals=new Vector3[rest.Length];
            part=new int[rest.Length];
            var uv=mesh.uv2;
            if (uv.Length!=rest.Length || originalNormals.Length!=rest.Length)
            {
                Debug.LogError("Scorpion motion channel missing",this);
                enabled=false;
                return;
            }
            for(int i=0;i<rest.Length;i++) part[i]=Mathf.Clamp((int)(uv[i].x*16),0,10);
            for(int i=1;i<=6;i++)
            {
                int row=(i-1)%3;
                pivots[i]=new Vector3((i<=3?1:-1)*(.18f+.061f*row),-.07f,-.27f+.269f*row-(i>3?.038f:0));
            }
            pivots[7]=new Vector3(.26f,-.06f,.34f);
            pivots[8]=new Vector3(-.26f,-.06f,.34f);
            pivots[9]=pivots[10]=new Vector3(0,-.055f,-.31f);
            agent=GetComponent<NavMeshAgent>();
            phase=(GetInstanceID()%71)*.14f;
        }

        public void Strike() => attack=Time.time;
        public void Recoil() => hurt=Time.time;

        void LateUpdate()
        {
            if (Time.deltaTime<=0) return;
            float speed=agent && agent.enabled && agent.isOnNavMesh ? agent.velocity.magnitude : 0;
            walk=Mathf.MoveTowards(walk,Mathf.Clamp01(speed/.8f),Time.deltaTime*9);
            phase+=Time.deltaTime*(2+speed*5);
            float t=Time.time-attack;
            float pull=Mathf.SmoothStep(0,1,t/(contactTime*.54f));
            float sweep=Mathf.SmoothStep(0,1,(t/contactTime-.54f)/.46f);
            float recover=Mathf.SmoothStep(0,1,(t-contactTime)/recovery);
            float strike=(sweep-.42f*(pull-sweep))*(1-recover);
            float flinch=Mathf.Clamp01(1-(Time.time-hurt)/.18f);
            float breath=Mathf.Sin(Time.time*2.7f+GetInstanceID()%17);
            Vector3 lunge=new Vector3(0,breath*.009f+walk*Mathf.Abs(Mathf.Sin(phase))*.018f,.32f*strike-.047f*flinch);
            turns[0]=Quaternion.identity;
            for(int i=1;i<=6;i++)
            {
                float side=i<=3?1:-1;
                float beat=phase+(i%2)*Mathf.PI;
                turns[i]=Quaternion.Euler(0,side*stride*walk*Mathf.Sin(beat),
                    side*walk*14*Mathf.Max(0,Mathf.Cos(beat)));
            }
            float spread=clawSwing*(.5f+.45f*Mathf.Sin(phase*.8f)+strike);
            turns[7]=Quaternion.Euler(-4*breath+strike*7,spread,0);
            turns[8]=Quaternion.Euler(4*breath+strike*7,-spread,0);
            turns[9]=turns[10]=Quaternion.Euler(tailSwing*strike+breath*3-6*flinch,0,4*Mathf.Sin(phase*.5f)*(1-strike));
            // Bend the tip around the high joint separately from the base.
            var tip=Quaternion.Euler(-55*strike,0,0);
            var joint=new Vector3(0,.84f,-.28f);
            for(int i=0;i<rest.Length;i++)
            {
                int j=part[i];
                Vector3 p=rest[i], n=originalNormals[i];
                float reach=0;
                if(j>=9)
                {
                    reach=.26f*Mathf.Max(0,strike)*Mathf.SmoothStep(0,1,(p.z+.54f)*1.25f);
                    float blend=Mathf.SmoothStep(0,1,(p.z+.4f)*3.2f);
                    p=Vector3.Lerp(p,joint+tip*(p-joint),blend);
                    n=Vector3.Lerp(n,tip*n,blend);
                }
                points[i]=pivots[j]+turns[j]*(p-pivots[j])+lunge+Vector3.forward*reach;
                normals[i]=turns[j]*n;
            }
            mesh.vertices=points;
            mesh.normals=normals;
            mesh.RecalculateBounds();
        }

        void OnDestroy() { if (mesh) Destroy(mesh); }
    }
}
