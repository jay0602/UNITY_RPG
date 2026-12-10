using UnityEngine;
using UnityEngine.AI;

public sealed partial class CourtSwordsman
{
    Transform spawnBoard;
    bool NearSpawnBoard => spawnBoard && (transform.position-spawnBoard.position).sqrMagnitude <= 2.8f*2.8f;
    static readonly string[] SpawnLabels = { "史萊姆", "苔石投手", "骷髏劍士", "小 BOSS · 棍棒巨魔" };

    int trialWave, remaining;
    float trialStart, finishTime;
    bool trialPractice;
    readonly bool[] previousSpawns = new bool[4];
    public bool InTrial => trialWave > 0;

    void StartTrial()
    {
        for (int i=0;i<previousSpawns.Length;i++)
            previousSpawns[i] = enemies[i].gameObject.activeSelf;
        trialPractice = MovementPractice;
        Restart();
        motor.enabled = false;
        transform.position = new Vector3(-2f,.09f,-2.6f);
        motor.enabled = true;
        MovementPractice = false;
        for (int i=0;i<previousSpawns.Length;i++) enemies[i].SetSpawnEnabled(false);
        trialStart = Time.time;
        NextWave();
    }

    void NextWave()
    {
        trialWave++;
        remaining = trialWave == 3 ? 1 : 2;
        if (trialWave == 1)
        {
            slime.SetSpawnEnabled(true);
            SpawnThrownSlime(slime.transform.position + Vector3.right*1.6f);
        }
        else if (trialWave == 2)
        {
            enemies[1].SetSpawnEnabled(true);
            enemies[2].SetSpawnEnabled(true);
        }
        else enemies[3].SetSpawnEnabled(true);
    }

    public void TrialKill(CourtEnemy enemy)
    {
        if (enemy.wild || !InTrial || remaining == 0 || (trialWave == 3 && !enemy.IsTroll)) return;
        remaining--;
        if (trialWave == 3)
        {
            finishTime = Time.time-trialStart;
            ClearSummons();
            enemy.CancelAttack();
            enemy.SetSpawnEnabled(false);
        }
    }

    void LeaveTrial()
    {
        trialWave = remaining = 0;
        ClearSummons();
        for (int i=0;i<previousSpawns.Length;i++)
        {
            enemies[i].SetSpawnEnabled(previousSpawns[i]);
            if (previousSpawns[i]) enemies[i].ResetEncounter();
        }
        MovementPractice = trialPractice;
    }

    void DrawTrialStatus(float width)
    {
        if (!InTrial) return;
        string status = remaining > 0 ? $"庭院試煉　第 {trialWave}/3 波　剩餘 {remaining}" :
            trialWave == 3 ? $"試煉通關　{finishTime:0.0} 秒　｜　F 返回庭院" :
            $"第 {trialWave} 波完成　｜　準備好後按 F 開下一波";
        GUI.Box(new Rect(width/2-160,49,320,30),status);
    }

    void CreateSpawnBoard()
    {
        spawnBoard = new GameObject("Monster spawn board").transform;
        spawnBoard.position = new Vector3(-13.5f, 0f, -9.8f);
        spawnBoard.rotation = Quaternion.LookRotation(new Vector3(-1,0,-1));
        BoardPiece("Stand", new Vector3(0,.64f,0),new Vector3(.17f,1.28f,.18f),new Color(.34f,.23f,.15f));
        BoardPiece("Frame", new Vector3(0,1.26f,0),new Vector3(1.42f,.82f,.18f),new Color(.48f,.33f,.19f));
        BoardPiece("Panel", new Vector3(0,1.26f,-.10f),new Vector3(1.28f,.67f,.035f),new Color(.12f,.22f,.22f));
        var sign = new GameObject("Interaction key").AddComponent<TextMesh>();
        sign.transform.SetParent(spawnBoard,false);
        sign.transform.localPosition = new Vector3(0,1.26f,-.13f);
        sign.anchor = TextAnchor.MiddleCenter;
        sign.alignment = TextAlignment.Center;
        sign.fontSize = 52;
        sign.characterSize = .10f;
        sign.text = "[ F ]";
        var obstacle = spawnBoard.gameObject.AddComponent<NavMeshObstacle>();
        obstacle.shape = NavMeshObstacleShape.Box;
        obstacle.center = Vector3.up*.8f;
        obstacle.size = new Vector3(1.42f,1.7f,.22f);
        obstacle.carving = true;
    }

    void BoardPiece(string name, Vector3 position, Vector3 size, Color color)
    {
        var piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
        piece.name = name;
        piece.transform.SetParent(spawnBoard,false);
        piece.transform.localPosition = position;
        piece.transform.localScale = size;
        var tint = new MaterialPropertyBlock();
        tint.SetColor("_Color",color);
        piece.GetComponent<Renderer>().SetPropertyBlock(tint);
    }

    void DrawSpawnBoard(float width,float height)
    {
        float panelHeight = 156 + SpawnLabels.Length*47;
        Rect panel = new Rect((width-360)/2,(height-panelHeight)/2,360,panelHeight);
        GUI.Box(panel,"怪物生成控制板");
        for (int i=0; i<SpawnLabels.Length; i++)
        {
            CourtEnemy enemy = enemies[i];
            bool spawning = enemy.gameObject.activeSelf;
            string status = spawning ? "已開啟" : "已關閉";
            if (GUI.Button(new Rect(panel.x+24,panel.y+39+i*47,312,39),SpawnLabels[i]+"　　　"+status))
            {
                if (waveTarget == enemy) waveTarget = null;
                if (risingLaunched == enemy) risingLaunched = null;
                if (spawning && enemy.IsTroll) ClearSummons();
                enemy.SetSpawnEnabled(!spawning);
            }
        }
        if (GUI.Button(new Rect(panel.x+24,panel.yMax-100,312,39),"開始三波試煉（重置角色與道具）"))
        {
            SetMenu(Menu.None);
            SetCapture(true);
            StartTrial();
            return;
        }
        if (GUI.Button(new Rect(panel.x+96,panel.yMax-56,168,35),"返回庭院　[F]"))
        {
            SetMenu(Menu.None);
            SetCapture(true);
        }
    }
}
