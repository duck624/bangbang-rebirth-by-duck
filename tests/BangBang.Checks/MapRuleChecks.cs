using System.Text.Json;
using BangBang.Application;
using BangBang.Contracts;
using BangBang.Domain;
using BangBang.Infrastructure;

static class MapRuleChecks
{
    private sealed class Probe(SourceActorState actor):SourceBattleKit(actor)
    {
        public int Spawns,Casts;
        public override IReadOnlyDictionary<int,int> Slots {get;}=new Dictionary<int,int>{{0,1000001},{1,1000002},{2,1000003},{10,1000004}};
        public override void Spawn(long now)=>Spawns++;
        public override void Cast(int slot,MapPoint start,MapPoint dest,int target,long now)=>Casts++;
        public override void Event(SourceKitEvent value,long now){}
        public override bool Piercing(SourceFlight flight)=>false;
        public override void Hit(SourceFlight flight,SourceActorState target,long now){}
    }
    public static void Run(string root,Action<bool,string> check)
    {
        var inventory=new SourceMapInventory(Path.Combine(root,"content/maps/source-map-catalog.json"));
        check(inventory.Entries.Count==117&&inventory.Entries.Count(m=>m.Family=="pve"&&m.Difficulty==0)==49&&inventory.Entries.Count(m=>m.Difficulty==1)==44,"Complete source map registry preserves 49 PvE stages and all 44 literal hard aliases");
        check(inventory.Resolve(5211).LayoutId==211&&inventory.Resolve(5211).Difficulty==1&&inventory.Resolve(40002).RoomType==7,"Hard requests preserve difficulty while boss keeps distinct room type");
        var tables=new SourceTables(Path.Combine(root,"content/templates"));var data=new SourceCombatData(tables);var maps=new SourceMaps(Path.Combine(root,"client/reference/battle-maps-source.json"),tables);
        SourceActorInfo[] Infos()=>[new(1,30000001,"1",10000077,6,1,new(600,600)),new(2,30000002,"2",10000030,6,1,new(800,600)),new(3,30000003,"3",10000064,6,2,new(1000,600))];
        SourceBattleArena World(int id,IReadOnlyList<SourceFlagDefinition>? flags=null,IReadOnlyList<SourcePortalDefinition>? portals=null)=>new(new(maps.Get(id)),data,Infos(),1000,a=>new Probe(a),()=>.9,a=>new SourcePkController(a,flags,portals));
        SixcubeFrame[] Packets(SourceBattleArena w)=>w.Drain().Select(e=>NativeMatchPresentation.Serialize(e.Fact,1001)).OfType<SixcubeFrame>().ToArray();
        void Compare(SixcubeFrame[] actual,JsonElement expected,string label)
        {
            var rows=expected.EnumerateArray().ToArray();
            check(actual.Length==rows.Length&&actual.Zip(rows).All(p=>p.First.MessageId==p.Second[0].GetInt32()&&Convert.ToBase64String(p.First.Payload)==p.Second[1].GetString()),label);
        }
        using var fixture=JsonDocument.Parse(File.ReadAllText(Path.Combine(root,"tests/fixtures/map-pk-source.json")));
        foreach(var c in fixture.RootElement.GetProperty("cases").EnumerateArray())
        {
            int id=c.GetProperty("map").GetInt32();var w=World(id);w.Drain();var controller=(SourcePkController)w.Match!;
            var ops=c.GetProperty("ops").EnumerateArray().ToArray();var events=c.GetProperty("events").EnumerateArray().ToArray();
            for(int i=0;i<ops.Length;i++)
            {
                var op=ops[i];long now=op.GetProperty("now").GetInt64();w.Advance(now);
                if(op.GetProperty("kind").GetString()=="damage")
                {
                    var from=w.Actor(op.GetProperty("source").GetInt32())!;var target=w.Actor(op.GetProperty("target").GetInt32())!;
                    var origin=op.GetProperty("stale").GetBoolean()?new ActorLife(from.Id,from.Generation-1):from.Life;
                    from.Damage(target,SourceDecimal.Parse(op.GetProperty("amount").GetString()!),now,"true",sourceLife:origin);
                }
                Compare(Packets(w),events[i].GetProperty("packets"),$"Map{id} source PK packet/state step{i}");
            }
            w.Advance(c.GetProperty("deadline").GetInt64());Compare(Packets(w),c.GetProperty("finish"),$"Map{id} exact native settlement matches Python");
            var hp=w.Actor(1)!.Hp;w.Actor(3)!.Damage(w.Actor(1)!,100000,w.Now+1,"true");w.Advance(w.Now+100000);
            check(controller.Finished&&hp==w.Actor(1)!.Hp&&Packets(w).Length==0,$"Map{id} terminal simulation immutable and settlement once");
            check(w.PresentationSnapshot().Any(f=>f.Fact is MatchResultFact),$"Map{id} reconnect replays committed result");
        }
        foreach(int id in SourcePkRules.Maps){var rule=SourcePkRules.For(id);check(rule.Seconds==(id is 30 or 40?150:id is 12 or 14 or 50 or 70 or 169?900:id is 7 or 9 or 10 or 37 or 170?600:id is 18 or 34?210:240),$"Map{id} source time policy");}
        var intro=World(4);var probe=(Probe)intro.Actor(1)!.Kit;intro.Cast(1,0,new(1000,600),3,3999);check(probe.Casts==0&&probe.Spawns==0,"PvP intro is authoritative and defers spawn passives");
        intro.Cast(1,0,new(1000,600),3,4000);check(probe.Casts==1&&probe.Spawns==1,"PvP intro unlocks exactly at source deadline");
        var noIntro=World(18);noIntro.Advance(1000);check(((Probe)noIntro.Actor(1)!.Kit).Spawns==1,"Source no-intro map starts kits immediately");
        var deaths=World(4);deaths.Advance(4000);deaths.Actor(1)!.Damage(deaths.Actor(3)!,100000,4000,"true");deaths.Advance(8999);check(!deaths.Actor(3)!.Alive,"Real PvP does not reuse map101 two-second respawn");deaths.Advance(9000);check(deaths.Actor(3)!.Alive&&deaths.Actor(3)!.PositionAt(9000)==deaths.Map.Spawn(2,respawn:true),"Real PvP respawns at source respawn location after five seconds");
        var capture=World(7,[new(0,new(600,600),0,0,2000,25)]);capture.Actor(2)!.Position=new(1300,600);capture.Actor(3)!.Position=new(1500,600);capture.Advance(3050);var flag=((SourcePkController)capture.Match!).Snapshot(3050).OfType<MatchFlagsFact>().Single().Flags.Single();check(flag.Camp==1,"Flag captures after two source seconds");capture.Drain();capture.Advance(6050);var facts=capture.Drain();check(((SourcePkController)capture.Match!).Score(1)==25&&facts.Count(f=>f.Fact is MatchFlagScoreFact)==1&&!facts.Any(f=>f.Fact is MatchScoreFact),"Flag score emits one delta without duplicate absolute score");
        capture.Actor(3)!.Position=new(600,600);capture.Advance(10050);check(((SourcePkController)capture.Match!).Snapshot(10050).OfType<MatchFlagsFact>().Single().Flags.Single().Camp==1,"Equal occupancy does not steal a flag");
        var doubled=World(7,[new(0,new(600,600),1,0,2000,25),new(1,new(600,600),1,0,2000,25),new(2,new(600,600),0,0,2000,25)]);doubled.Actor(2)!.Position=new(1300,600);doubled.Actor(3)!.Position=new(1500,600);doubled.Advance(6050);check(((SourcePkController)doubled.Match!).Score(1)==50,"Three-flag bonus evaluates ownership after all capture updates");
        SourceBattleArena Objects(double random=.9)=>new(new(maps.Get(4)),data,Infos(),1000,a=>new Probe(a),()=>random,a=>new SourcePkController(a,installObjects:true));
        var objects=Objects();objects.Advance(4000);var mapObjects=((SourcePkController)objects.Match!).Objects!;
        check(mapObjects.Nodes.Count==maps.Get(4).Script!.Npcs.Count(n=>n.Hp>0&&!n.ScriptOnly),"Authored map4 scenery and repair stations have live HP identities");
        var obstacle=mapObjects.Nodes.First(a=>SourceMapObjectKit.Ordinary(a.Info.MapNpc!));var original=obstacle.Hp;var walls=objects.Map.Walls.Count;
        objects.Actor(1)!.Damage(obstacle,100000,4001,"true");check(obstacle.Hp==original*SourceDecimal.Parse(".75"),"Ordinary scenery consumes exactly one quarter HP even under huge damage");
        for(int i=0;i<3;i++)objects.Actor(1)!.Damage(obstacle,1,4002+i,"true");
        check(!obstacle.Alive&&objects.Map.Walls.Count<walls&&((SourcePkController)objects.Match!).Score(1)==0,"Destroyed scenery opens collision without awarding a tank kill");
        objects.Advance(10000);check(!obstacle.Alive,"Static scenery never respawns through summon retirement");
        var live=mapObjects.Nodes.First(a=>a.Alive&&SourceMapObjectKit.Ordinary(a.Info.MapNpc!));var before=live.Hp;live.RestoreHp(1000,10000);objects.Actor(1)!.Buff(50353,10000,live);check(live.Hp==before&&!live.HasBuff(50353,10000),"Scenery rejects healing and crowd-control buffs");
        var nativeObject=Objects();nativeObject.Advance(4000);nativeObject.Drain();
        var sourceObject=fixture.RootElement.GetProperty("objects");int instance=sourceObject.GetProperty("definition").GetProperty("instance").GetInt32();
        var node=nativeObject.Actor((3<<26)|instance)!;int step=0;
        foreach(var expected in sourceObject.GetProperty("steps").EnumerateArray())
        {
            nativeObject.Actor(1)!.Damage(node,step==0?100000:1,4000,"true");
            var wire=NativeBattlePresentation.ForViewer(nativeObject,1,1001,nativeObject.Drain()).ToArray();
            var rows=expected.GetProperty("packets").EnumerateArray().Select(e=>new SixcubeFrame((ushort)e[0].GetInt32(),Convert.FromBase64String(e[1].GetString()!))).ToArray();
            check(node.Hp==SourceDecimal.Parse(expected.GetProperty("hp").GetString()!)&&wire.Length==rows.Length&&wire.Zip(rows).All(p=>p.First.MessageId==p.Second.MessageId&&p.First.Payload.SequenceEqual(p.Second.Payload)),$"Map object exact Python HP/removal packets step{step}");step++;
        }
        var other=Objects();check(other.Actors.Single(a=>a.Id==obstacle.Id).Alive,"Destroyed map state is isolated from another match");
        var repair=Objects();repair.Advance(4000);var station=((SourcePkController)repair.Match!).Objects!.Nodes.First(a=>a.Info.MapNpc!.Type==6&&a.Camp==1);
        var rect=station.Info.MapNpc!.Rectangle;var candidate=new[]{new MapPoint(rect.Left-48,station.Position.Y),new MapPoint(rect.Right+48,station.Position.Y),new MapPoint(station.Position.X,rect.Top-48),new MapPoint(station.Position.X,rect.Bottom+48)}.First(p=>repair.Map.CanWalkTo(p));
        repair.Actor(1)!.Position=candidate;repair.Actor(3)!.Damage(repair.Actor(1)!,1000,4000,"true");var damaged=repair.Actor(1)!.Hp;repair.Advance(4050);check(repair.Actor(1)!.HasBuff(10,4050)&&repair.Actor(1)!.HasBuff(11,4050),"Repair station starts its original five-second cast and fifteen-second reserve");
        repair.Actor(1)!.Position=new(1000,600);repair.Advance(9050);check(repair.Actor(1)!.Hp==SourceDecimal.Min(repair.Actor(1)!.MaxHp,damaged+repair.Actor(1)!.MaxHp*SourceDecimal.Parse(".2")),"Five captured 4-percent repair ticks continue after walking away");
        foreach(var (random,template) in new[]{(.01,105),(.2,106)})
        {
            var ammo=Objects(random);ammo.Advance(4000);var shooter=ammo.Actor(1)!;shooter.Position=ammo.Map.Script!.AirDrops[0];ammo.Advance(61000);ammo.Drain();
            int bullet=data.Row("TankBaseTemplate_table",("nTankId",shooter.Info.TankId)).Int("nBullet");var start=shooter.PositionAt(61000);ammo.Shoot(shooter,bullet,start,new(start.X+100,start.Y),10,"physical",basic:true);var instant=ammo.Drain().Count(e=>e.Fact is ProjectileFact);
            check(instant==(template==105?3:1),$"Pickup{template} preserves source immediate scatter versus delayed burst");
            if(template==106){ammo.Advance(61100);var first=ammo.Drain().Count(e=>e.Fact is ProjectileFact);ammo.Advance(61200);var second=ammo.Drain().Count(e=>e.Fact is ProjectileFact);check(first==1&&second==1,"Burst extras launch at separate 100/200ms source events");}
        }
    }
}
