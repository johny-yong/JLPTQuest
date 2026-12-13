using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace JLPTQuest
{
    //The realm's floors stacked up like a tower, boss on top. Tapping an open floor opens its preview
    public class TowerScreen : MenuPanel
    {
        [SerializeField] private FloorTile tileTemplate; //Kept switched off, every floor is a copy of it
        [SerializeField] private RectTransform floorList;
        [SerializeField] private ScrollRect scroll;
        [SerializeField] private TMP_Text realmLabel;
        [SerializeField] private RectTransform realmChips; //Realm 0, Realm 1, Realm 2 in that order. Empty finds "Realm Chips"

        private readonly List<FloorTile> tiles = new List<FloorTile>();
        private readonly List<Image> chipFaces = new List<Image>();
        private readonly List<TMP_Text> chipLabels = new List<TMP_Text>();

        public override void Init(MenuRouter router)
        {
            base.Init(router);
            tileTemplate.gameObject.SetActive(false);
            if (realmChips == null) realmChips = transform.Find("Realm Chips") as RectTransform;
            if (realmChips == null) return;

            //The chips switch realms. Realm 2 isn't built yet, so it stays a dim promise
            for (int i = 0; i < realmChips.childCount; i++)
            {
                Transform chip = realmChips.GetChild(i);
                int realm = i;
                chipFaces.Add(chip.GetComponent<Image>());
                chipLabels.Add(chip.GetComponentInChildren<TMP_Text>());
                if (realm > 1) continue;
                Button button = chip.GetComponent<Button>();
                if (button == null) button = chip.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.ColorTint;
                button.onClick.AddListener(() => Router.SetRealm(realm));
            }
        }

        public override void Open()
        {
            base.Open();
            Rebuild();
            PaintChips();

            //Start at the bottom, you climb up
            Canvas.ForceUpdateCanvases();
            scroll.verticalNormalizedPosition = 0f;
        }

        private void PaintChips()
        {
            for (int i = 0; i < chipFaces.Count; i++)
            {
                bool on = i == Router.Realm;
                bool locked = i > 1;
                if (chipFaces[i] != null) chipFaces[i].color = on ? InkColors.GoldChip : InkColors.LacquerLow;
                if (chipLabels[i] != null) chipLabels[i].color = on ? InkColors.GoldLight : locked ? InkColors.MoonDim : InkColors.MoonFaint;
            }
        }

        private void Rebuild()
        {
            foreach (FloorTile tile in tiles) Destroy(tile.gameObject);
            tiles.Clear();

            Progress progress = Router.Progress;
            List<StageData> floors = Router.Floors();
            for (int i = floors.Count - 1; i >= 0; i--)
            {
                StageData stage = floors[i];
                FloorState state = progress.IsCleared(stage.id) ? FloorState.Cleared : progress.IsUnlocked(stage, floors) ? FloorState.Next : FloorState.Locked;
                FloorTile tile = Instantiate(tileTemplate, floorList);
                tile.gameObject.SetActive(true);
                tile.Show(stage, Router.IsBoss(stage), state, progress.Stars(stage.id), progress.HardestCleared(stage.id), () => Router.PreviewFloor(stage));
                tiles.Add(tile);
            }
            PressSquash.AddTo(floorList);

            string what = Router.Realm == KanaCourse.Realm ? "Hiragana from zero to your first sentence" : "Minna no Nihongo lessons 1–6";
            realmLabel.text = what + "   ·   ★ " + progress.TotalStars(floors) + " / " + floors.Count * 3;
        }
    }
}
