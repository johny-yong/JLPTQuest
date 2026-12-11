using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class RyuComparisonBuilder
{
    const string Folder = "Assets/_Project/Experiments/RyuSpriteReview/";
    const string Art = "Assets/_Project/Art/Characters/Ryu/";

    [MenuItem("Tools/JLPTQuest/Build Home Sprite Comparison")]
    static void Build()
    {
        var rows = new[] {
            Load("Original 8", Art+"HomeSheet.png", 8),
            Load("Original 16", Art+"16FramesVer/HomeSheet.png", 16),
            Load("Cleaned 8", Folder+"Home8.png", 8),
            Load("Cleaned 16", Folder+"Home16.png", 16)
        };
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        try
        {
            var root = new GameObject("Home sprite comparison");
            SceneManager.MoveGameObjectToScene(root, scene);
            var camera = root.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.12f, .14f, .18f);
            var comparison = root.AddComponent<RyuSpriteComparison>();
            comparison.variants = rows;
            var companion = AssetDatabase.LoadAssetAtPath<JLPTQuest.CompanionData>("Assets/_Project/Data/Companions/Ryu.asset");
            var names = new[] {"Home","Idle","Attack","Rising","Seal","Block","Hurt","Cheer"};
            var active = new[] {companion.homeFrames,companion.idleFrames,companion.attackFrames,companion.risingFrames,
                companion.sealFrames,companion.blockFrames,companion.hurtFrames,companion.cheerFrames};
            var speed = companion.animationSpeeds;
            var rates = new[] {speed.homeIdle,speed.battleIdle,speed.attack,speed.attack,speed.attack,speed.block,speed.hurt,speed.cheer};
            comparison.sequences = names.Select((n,i) => new RyuSpriteComparison.Sequence {
                name=n, fps=rates[i] * 8f / active[i].Length, rows=new[] {Load("Source 8",Art+n+"Sheet.png",8),
                    Load("Source 16",Art+"16FramesVer/"+n+"Sheet.png",16),
                    new RyuSpriteComparison.Row {label="In game",frames=active[i]}}
                    .Concat(i==0 ? new[] {rows[3]} : new RyuSpriteComparison.Row[0]).ToArray()
            }).ToArray();
            EditorSceneManager.SaveScene(scene, Folder+"HomeComparison.unity");
        }
        finally { EditorSceneManager.CloseScene(scene, true); }
    }

    static RyuSpriteComparison.Row Load(string label, string path, int count)
    {
        var frames = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().OrderBy(s => s.name).ToArray();
        if (frames.Length != count) throw new System.InvalidOperationException(path + " imported " + frames.Length + " frames.");
        return new RyuSpriteComparison.Row { label = label, frames = frames };
    }
}
