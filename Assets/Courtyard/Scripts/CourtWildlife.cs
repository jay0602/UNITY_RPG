using UnityEngine;
using UnityEngine.AI;

public sealed partial class CourtSwordsman
{
    // Opposite verges are staggered along the bends of the nine-metre-wide north road.
    static readonly Vector2[] WildSites = {
        new Vector2(-13.0f,46.0f), new Vector2(13.0f,52.0f), new Vector2(-14.0f,70.0f), new Vector2(12.3f,82.4f),
        new Vector2(-20.9f,90.3f), new Vector2(4.2f,109.7f), new Vector2(-29.6f,129.2f), new Vector2(-1.3f,134.8f),
        new Vector2(-23.1f,158.5f), new Vector2(5.5f,157.5f), new Vector2(-3.5f,235.2f), new Vector2(27.7f,234.8f),
        new Vector2(5.6f,259.6f), new Vector2(31.8f,266.4f), new Vector2(4.2f,283.6f), new Vector2(28.4f,302.4f),
        new Vector2(-6.7f,307.1f), new Vector2(16.8f,326.9f), new Vector2(-18.9f,335.0f), new Vector2(0.1f,355.0f),
        new Vector2(-22.3f,370.7f), new Vector2(7.2f,375.3f), new Vector2(-24.1f,439.6f), new Vector2(0.9f,460.4f),
        new Vector2(-30.9f,474.3f), new Vector2(-4.8f,479.7f), new Vector2(-31.3f,503.3f), new Vector2(-3.2f,510.7f),
        new Vector2(-22.0f,539.4f), new Vector2(9.6f,532.6f), new Vector2(-4.2f,562.3f), new Vector2(25.3f,572.5f),
        new Vector2(-7.1f,578.1f), new Vector2(15.6f,595.9f), new Vector2(-0.2f,738.8f), new Vector2(30.9f,735.2f),
        new Vector2(8.9f,757.6f), new Vector2(34.5f,768.4f), new Vector2(7.0f,784.6f), new Vector2(27.4f,803.6f),
        new Vector2(-7.8f,807.9f), new Vector2(15.4f,828.1f), new Vector2(-22.7f,839.8f), new Vector2(-2.0f,853.3f),
        new Vector2(-27.6f,878.8f), new Vector2(0.9f,887.2f)
    };
    readonly CourtEnemy[] wildlife = new CourtEnemy[WildSites.Length];
    readonly float[] wildRespawn = new float[WildSites.Length];
    float nextWildCheck;

    void UpdateWildlife()
    {
        if (!Captured || InTrial || Time.timeScale <= 0 || Time.time < nextWildCheck) return;
        nextWildCheck = Time.time + 1;
        for (int i = 0; i < WildSites.Length; i++)
        {
            var site = new Vector3(WildSites[i].x, 0, WildSites[i].y);
            var resident = wildlife[i];
            if (resident)
            {
                if (resident.gameObject.activeSelf) continue;
                RemoveSummon(resident);
                wildlife[i] = null;
                wildRespawn[i] = Time.time + Random.Range(55f, 85f);
                continue;
            }
            float distance = Vector3.Distance(site, transform.position);
            if (Time.time < wildRespawn[i] || distance < (wildRespawn[i] > 0 ? 40 : 25) || distance > 105) continue;
            Vector2 offset = Random.insideUnitCircle * 2;
            Vector3 point = site + new Vector3(offset.x, 0, offset.y);
            if (!NavMesh.SamplePosition(point, out var floor, .65f, NavMesh.AllAreas)) continue;

            int roll = Random.Range(0,100);
            CourtEnemy enemy;
            if (roll < 38)
                enemy = CourtEnemy.Create(CourtEnemy.Kind.Wolf, this, floor.position);
            else
            {
                enemy = Instantiate(slime, floor.position, Quaternion.identity);
                enemy.SetSlimeCoat(roll < 60 ? CourtEnemy.Coat.Frost : roll < 80 ? CourtEnemy.Coat.Ember : CourtEnemy.Coat.Moss);
            }
            enemy.player = this;
            enemy.wild = true;
            enemy.summoned = false;
            enemy.transform.rotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0);
            enemy.gameObject.SetActive(true);
            RegisterEnemy(enemy);
            wildlife[i] = enemy;
        }
    }
}

public partial class CourtEnemy
{
    public bool wild { get; internal set; }
    enum Awareness { Patrol, Pursue, Search }
    Awareness awareness;
    float nextScan, forgetAt, nextWander;
    Vector3 lastSeen;

    void NoticePlayerHit()
    {
        if(!wild || awareness==Awareness.Pursue || Health<=0)return;
        lastSeen=player.transform.position;
        Vector3 toward=Vector3.ProjectOnPlane(lastSeen-transform.position,Vector3.up);
        if(toward.sqrMagnitude>.001f && (phase==Phase.Chase || phase==Phase.Recover))
            transform.rotation=Quaternion.LookRotation(toward);
        awareness=Awareness.Pursue;
        nextScan=Time.time+.35f;
        forgetAt=Time.time+2.5f;
        nextWander=repath=0;
    }
    bool CanSeePlayer(Vector3 delta)
    {
        float range = kind == Kind.Slime ? 13 : 19;
        Vector3 flat = Vector3.ProjectOnPlane(delta, Vector3.up);
        if (delta.sqrMagnitude > range*range) return false;
        if (awareness == Awareness.Patrol && Vector3.Dot(transform.forward, flat.normalized) < .5f) return false;
        return !Physics.Linecast(transform.position + Vector3.up*.85f, player.transform.position + Vector3.up*.9f,
            1, QueryTriggerInteraction.Ignore);
    }

    bool PatrolInsteadOfFight(Vector3 delta)
    {
        if (Time.time >= nextScan)
        {
            nextScan = Time.time + .18f;
            bool inTerritory = !player.InTrial && (player.transform.position-spawn).sqrMagnitude < 30*30
                && (transform.position-spawn).sqrMagnitude < 30*30;
            if (inTerritory && CanSeePlayer(delta))
            {
                if (awareness != Awareness.Pursue) repath = 0;
                awareness = Awareness.Pursue;
                lastSeen = player.transform.position;
                forgetAt = Time.time + 2.5f;
            }
            else if (awareness != Awareness.Patrol)
            {
                if (!inTerritory || Time.time >= forgetAt)
                {
                    awareness = Awareness.Patrol;
                    CancelAttack();
                    nextWander = 0;
                }
                else if (awareness == Awareness.Pursue)
                {
                    awareness = Awareness.Search;
                    repath = 0;
                }
            }
        }
        if (phase != Phase.Chase || awareness == Awareness.Pursue) return false;
        agent.isStopped = false;
        if (awareness == Awareness.Search)
        {
            if (repath <= 0) { agent.SetDestination(lastSeen); repath = .4f; }
        }
        else
        {
            agent.speed *= .42f;
            if (Time.time >= nextWander)
            {
                nextWander = Time.time + Random.Range(3f, 6f);
                Vector2 offset = Random.insideUnitCircle * 8;
                Vector3 point = spawn + new Vector3(offset.x, 0, offset.y);
                if (NavMesh.SamplePosition(point, out var ground, 2, NavMesh.AllAreas))
                    agent.SetDestination(ground.position);
            }
        }
        return true;
    }
}
