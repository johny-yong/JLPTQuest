using UnityEditor;
using StoryStage.Editor;
using UnityEngine;

namespace JLPTQuest.EditorTools
{
    [InitializeOnLoad]
    static class QuestStoryFields
    {
        static QuestStoryFields() => EditorApplication.delayCall+=Register;
        static void Register()
        {
            var keys=StoryFields.Sources;
            var outcomes=StoryFields.Outcomes;
            keys["Player/Starting path"]="path";
            keys["Player/Stars"]="stars";
            keys["Player/Mistake deck size"]="mistakes";
            keys["Player/Accuracy last ten (%)"]="lastAccuracy";
            keys["Clock/Local hour"]="hour";
            keys["Bond/Nora"]="bond.nora";
            keys["Bond/Ryū"]="bond.ryu";
            foreach(var screen in new[]{MenuScreen.Tower,MenuScreen.Codex,MenuScreen.Home,MenuScreen.Companions,MenuScreen.Settings,MenuScreen.Title,MenuScreen.Intro})
                outcomes["Go to/"+screen]="menu."+screen;
            outcomes["Go to/Proficiency Selection"]="menu."+MenuScreen.ProficiencySelection;
            void Stage(string id,string name)
            {
                keys["Cleared/"+id+" · "+name]="cleared."+id;
                outcomes["Start battle/"+id+" · "+name]="battle."+id;
            }
            foreach(var floor in KanaCourse.Course)
            {
                Stage(floor.Id,floor.title);
                foreach(var kana in floor.kana)keys["Kana/Floor "+floor.floor+"/"+kana]="study.kana-"+kana;
                foreach(var word in floor.words)keys["Word/"+word.kana+" · "+word.meaning]="study."+word.Id;
            }
            var db=AssetDatabase.LoadAssetAtPath<ContentDatabase>("Assets/_Project/Data/Generated/ContentDatabase.asset");
            if(!db)return;
            foreach(var stage in db.stages)Stage(stage.id,stage.title);
            foreach(var grammar in db.grammar)keys["Grammar box/"+grammar.id]="grammar."+grammar.id;
            foreach(var enemy in db.enemies)if(!string.IsNullOrWhiteSpace(enemy.wordSeal))keys["Word seal/"+enemy.id]="seal."+enemy.wordSeal;
        }
    }
}
