"""Exercise the production controller in Godot with small combat-event test doubles.

Stable/Beta builds separately verify the real game API. This test isolates scene
lifecycle, multiplayer skin mapping and rapid power changes without starting a run.
"""
from pathlib import Path
import shutil
import subprocess
import tempfile

repo = Path(__file__).resolve().parents[1]
work = Path(tempfile.mkdtemp(prefix='penance-barrier-test-'))
godot = 'D:/Godot_v4.5.1-stable_mono_win64/Godot_v4.5.1-stable_mono_win64_console.exe'
shutil.copytree(repo/'PenanceMod/effects/barriers', work/'PenanceMod/effects/barriers')
shutil.copyfile(repo/'PenanceModCore/Scripts/BarrierVfxController.cs', work/'BarrierVfxController.cs')
shutil.copyfile(repo/'PenanceModCore/Scripts/PenanceSkinState.cs', work/'PenanceSkinState.cs')
(work/'Test.csproj').write_text('''<Project Sdk="Godot.NET.Sdk/4.5.1"><PropertyGroup><TargetFramework>net9.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable><LangVersion>12</LangVersion></PropertyGroup></Project>''')
(work/'project.godot').write_text('''config_version=5
[application]
config/name="Penance Barrier Integration Test"
run/main_scene="res://TestMain.tscn"
[dotnet]
project/assembly_name="Test"
''')
(work/'TestMain.tscn').write_text('''[gd_scene load_steps=2 format=3]
[ext_resource type="Script" path="res://TestMain.cs" id="1"]
[node name="Test" type="Node"]
script = ExtResource("1")
''')
(work/'Stubs.cs').write_text('''using Godot;
namespace MegaCrit.Sts2.Core.Models { public class PowerModel { public int Amount; } }
namespace PenanceMod.PenanceModCode.Powers { public class BarrierPower : MegaCrit.Sts2.Core.Models.PowerModel {} }
namespace MegaCrit.Sts2.Core.Entities.Players { public class Player { public ulong NetId; public object Character = new(); } }
namespace MegaCrit.Sts2.Core.Entities.Creatures {
    using MegaCrit.Sts2.Core.Models;
    using PenanceMod.PenanceModCode.Powers;
    public class Creature {
        public MegaCrit.Sts2.Core.Entities.Players.Player? Player;
        public MegaCrit.Sts2.Core.Nodes.Combat.NCreature Node = null!;
        public object? CombatState = new(); public bool IsDead;
        public BarrierPower? Barrier;
        public event Action<PowerModel>? PowerApplied, PowerRemoved;
        public event Action<PowerModel,int,bool>? PowerIncreased;
        public event Action<PowerModel,bool>? PowerDecreased;
        public event Action<Creature>? Died, Revived;
        public T? GetPower<T>() where T:class => Barrier as T;
        public int Subscribers => (PowerApplied?.GetInvocationList().Length??0)+(PowerRemoved?.GetInvocationList().Length??0)+(PowerIncreased?.GetInvocationList().Length??0)+(PowerDecreased?.GetInvocationList().Length??0)+(Died?.GetInvocationList().Length??0)+(Revived?.GetInvocationList().Length??0);
        public void Set(int amount) {
            if (Barrier == null) { Barrier = new(){Amount=amount}; PowerApplied?.Invoke(Barrier); }
            else { int old = Barrier.Amount; Barrier.Amount=amount; if(amount>old) PowerIncreased?.Invoke(Barrier,amount-old,false); else PowerDecreased?.Invoke(Barrier,false); }
        }
        public void Remove() { var p=Barrier; Barrier=null; if(p!=null) PowerRemoved?.Invoke(p); }
        public void Die() { IsDead=true; Died?.Invoke(this); }
        public void Revive() { IsDead=false; Revived?.Invoke(this); }
    }
}
namespace MegaCrit.Sts2.Core.Nodes.Combat {
    public partial class NCreature : Node2D { public MegaCrit.Sts2.Core.Entities.Creatures.Creature Entity=null!; public NCreatureVisuals Visuals=null!; }
    public partial class NCreatureVisuals : Node2D { public Control Bounds = new(){Position=new(-120,-290),Size=new(240,290)}; }
}
namespace MegaCrit.Sts2.Core.Helpers {
    public static class CreatureExtensions { public static MegaCrit.Sts2.Core.Nodes.Combat.NCreature GetCreatureNode(this MegaCrit.Sts2.Core.Entities.Creatures.Creature c)=>c.Node; }
}
namespace PenanceMod.PenanceModCode.Character {
    public class PenanceMod { public static string GetVisualPath(int skin)=>$"res://PenanceMod/scenes/Penance_anim_skin{skin}.tscn"; }
}
''')
(work/'TestMain.cs').write_text('''using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes.Combat;
using PenanceMod.PenanceModCode.Scripts;
using PenanceMod.Scripts.Utils;
using PenanceCharacter = PenanceMod.PenanceModCode.Character.PenanceMod;
public partial class TestMain : Node {
    private int checks;
    private void Check(bool value,string message) { if(!value) throw new Exception(message); checks++; }
    private async Task Frames(int count) { for(int i=0;i<count;i++) await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame); }
    private NCreature Actor(ulong id, bool penance, int skin, bool restored=false) {
        var entity=new Creature { Player=new Player { NetId=id,Character=penance?new PenanceCharacter():new object() } };
        var node=new NCreature { Entity=entity,Visuals=new NCreatureVisuals { SceneFilePath=penance?PenanceCharacter.GetVisualPath(skin):"res://other.tscn" } };
        entity.Node=node; PenanceSkinState.SetSkin(id,skin);
        node.AddChild(node.Visuals); node.Visuals.AddChild(node.Visuals.Bounds); AddChild(node);
        if(restored) entity.Set(10);
        var controller=new BarrierVfxController { Name=BarrierVfxController.NodeName };
        controller.Initialize(node); node.AddChild(controller); return node;
    }
    private AnimatedSprite2D? Effect(NCreature n)=>n.Visuals.GetNodeOrNull<AnimatedSprite2D>("Penance_BarrierVfx");
    public override async void _Ready() {
        try {
            var nodes=new[]{Actor(1,true,0),Actor(2,true,1),Actor(3,true,2),Actor(4,false,2)};
            var expected=new[]{"Default","Snow","Epoque","Default"};
            foreach(var n in nodes) Check(Effect(n)==null,"Shield displayed without barrier");
            for(int i=0;i<nodes.Length;i++) {
                var n=nodes[i];n.Entity.Set(20);var e=Effect(n)!;
                Check(e.SceneFilePath.EndsWith($"Barrier{expected[i]}2D.tscn"),"Wrong skin/player mapping");
                Check(e.Visible&&e.Animation=="start","Gain did not start shield");
                Check(e.Scale.X>1&&e.Position.Y>-290&&e.Position.Y<20,"Character fit invalid");
            }
            await Frames(50);
            foreach(var n in nodes) {
                var e=Effect(n)!; Check(e.Animation=="loop","Start did not return to loop");
                n.Entity.Set(25); Check(Effect(n)==e&&e.Animation=="loop","Stacking duplicated/restarted VFX");
                n.Entity.Set(15); Check(e.Animation=="loop","Non-damage cost played hit");
                BarrierVfxController.PlayHit(n.Entity); Check(e.Animation=="hit","Damage did not play hit");
                n.Entity.Set(0); Check(e.Animation=="break","Depletion did not break");
                BarrierVfxController.PlayHit(n.Entity); Check(e.Animation=="break","Hit overwrote break");
                n.Entity.Set(5); Check(e.Animation=="start"&&e.Visible,"Same-frame reacquisition failed");
                n.Entity.Remove(); Check(e.Animation=="break","Removal did not break");
            }
            await Frames(50);
            foreach(var n in nodes) Check(!Effect(n)!.Visible,"Removed barrier stayed visible");
            var restore=Actor(5,true,2,true);Check(Effect(restore)!.Visible,"Restored barrier not shown");
            restore.Entity.Die();await Frames(2);Check(Effect(restore)==null,"Death kept VFX");
            restore.Entity.Revive();Check(Effect(restore)!.Visible,"Revive did not restore VFX");
            restore.Visuals.SceneFilePath=PenanceCharacter.GetVisualPath(1);
            await Frames(2);Check(Effect(restore)!.SceneFilePath.EndsWith("BarrierSnow2D.tscn"),"Displayed skin change not reflected");
            restore.Visuals.SceneFilePath="res://custom.tscn";PenanceSkinState.SetSkin(5,2);
            await Frames(2);Check(Effect(restore)!.SceneFilePath.EndsWith("BarrierEpoque2D.tscn"),"Per-player fallback skin failed");
            var old=restore.Visuals;restore.Visuals=new NCreatureVisuals();restore.AddChild(restore.Visuals);restore.Visuals.AddChild(restore.Visuals.Bounds);
            await Frames(3);Check(Effect(restore)!=null&&old.GetNodeOrNull("Penance_BarrierVfx")==null,"Visual replacement not followed");old.QueueFree();
            foreach(var n in nodes.Append(restore)) {
                Check(n.Entity.Subscribers==6,"Unexpected event subscriptions");
                var entity=n.Entity; n.QueueFree();await Frames(2);Check(entity.Subscribers==0,"Subscriptions leaked after teardown");
            }
            GD.Print($"BARRIER_INTEGRATION_OK checks={checks}");GetTree().Quit();
        } catch(Exception e) { GD.PushError(e.ToString()); GetTree().Quit(1); }
    }
}
''')
log = repo/'build/barrier_runtime_integration.log'
with log.open('w',encoding='utf8') as output:
    for command in [
        [godot,'--headless','--editor','--import','--path',str(work),'--quit'],
        ['dotnet','build',str(work/'Test.csproj'),'-v:minimal'],
        [godot,'--headless','--path',str(work),'--fixed-fps','30','--quit-after','240'],
    ]:
        result = subprocess.run(command,cwd=work,stdout=output,stderr=subprocess.STDOUT,timeout=120)
        output.flush()
        if result.returncode: raise SystemExit(f'Failed ({result.returncode}); see {log}')
assert 'BARRIER_INTEGRATION_OK' in log.read_text(encoding='utf8'), f'Test did not complete: {log}'
print(log.read_text(encoding='utf8')[-2200:])
