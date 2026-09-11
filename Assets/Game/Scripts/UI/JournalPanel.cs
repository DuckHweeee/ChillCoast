using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ChillCoast
{
    /// <summary>A grid of every catchable species; silhouettes until the player lands one.</summary>
    public class JournalPanel : MonoBehaviour
    {
        public RectTransform grid;
        public Text counter;
        public GameObject entryTemplate;

        readonly List<GameObject> _entries = new List<GameObject>();

        public void Refresh()
        {
            var gm = GameManager.Instance;
            var db = gm.FishDatabase;
            var discovered = gm.Progress.Discovered;

            EnsureEntries(db.species.Count);

            int shown = 0, found = 0;
            foreach (var species in db.species)
            {
                if (species == null || species.isJunk) continue;

                var entry = _entries[shown++];
                entry.SetActive(true);

                bool known = discovered.Contains(species.id);
                if (known) found++;

                var icon = entry.transform.GetChild(0).GetComponent<Image>();
                icon.sprite = species.icon;
                icon.color = known ? Color.white : new Color(0f, 0f, 0f, 0.55f);

                var label = entry.transform.GetChild(1).GetComponent<Text>();
                label.text = known ? species.displayName : "???";
                label.color = known ? Color.white : new Color(1f, 1f, 1f, 0.4f);
            }

            for (int i = shown; i < _entries.Count; i++) _entries[i].SetActive(false);
            counter.text = $"Đã sưu tầm {found}/{shown} loài";
        }

        void EnsureEntries(int count)
        {
            while (_entries.Count < count)
            {
                var go = Instantiate(entryTemplate, grid);
                go.name = $"Entry{_entries.Count}";
                _entries.Add(go);
            }
        }
    }
}
