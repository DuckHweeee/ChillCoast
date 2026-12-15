using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ChillCoast
{
    /// <summary>Owns every screen panel and the always-on HUD. All references are wired by the scene builder.</summary>
    public class UIManager : MonoBehaviour
    {
        public static UIManager Instance { get; private set; }

        [Header("HUD")]
        public Text coinsLabel;
        public Text clockLabel;
        public Text zoneLabel;
        public Text holdLabel;
        public Text promptLabel;
        public Text messageLabel;

        [Header("Panels")]
        public GameObject shopPanel;
        public GameObject journalPanel;
        public GameObject pausePanel;
        public GameObject inventoryPanel;

        [Header("Dialogue")]
        public DialogueBox dialogue;

        [Header("Refs")]
        public PlayerInteraction interaction;
        public ShopPanel shop;
        public JournalPanel journal;
        public InventoryPanel inventory;

        float _messageTimer;

        /// <summary>Feature panels (quests, settings…) register here so CloseAll / Escape handle them too.</summary>
        readonly List<GameObject> _extraPanels = new List<GameObject>();

        public void RegisterPanel(GameObject panel)
        {
            if (panel != null && !_extraPanels.Contains(panel)) _extraPanels.Add(panel);
        }

        /// <summary>Open a registered feature panel exclusively (closes everything else, blocks gameplay).</summary>
        public void OpenPanel(GameObject panel, string id)
        {
            CloseAll();
            panel.SetActive(true);
            GameManager.Instance.SetUIBlocking(true);
            GameEvents.RaisePanelOpened(id);
        }

        public bool AnyPanelOpen
        {
            get
            {
                if (shopPanel.activeSelf || journalPanel.activeSelf || inventoryPanel.activeSelf || pausePanel.activeSelf) return true;
                foreach (var p in _extraPanels) if (p != null && p.activeSelf) return true;
                return false;
            }
        }

        void Awake() => Instance = this;

        void Start()
        {
            var gm = GameManager.Instance;
            gm.MessagePosted += ShowMessage;
            gm.Progress.Changed += RefreshHud;

            CloseAll();
            RefreshHud();
        }

        void OnDestroy()
        {
            var gm = GameManager.Instance;
            if (gm != null)
            {
                gm.MessagePosted -= ShowMessage;
                gm.Progress.Changed -= RefreshHud;
            }
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            var gm = GameManager.Instance;
            // One frame on the way in or out of play mode runs before Awake or after teardown.
            if (gm == null) return;

            if (clockLabel != null && gm.Time != null)
                clockLabel.text = $"Ngày {gm.Time.day}   {gm.Time.ClockText}";

            if (zoneLabel != null && gm.Player != null)
            {
                var here = gm.Player.transform.position;
                zoneLabel.text = $"{ZoneManager.Instance.PlaceName(here)} · {ZoneManager.NameOf(ZoneManager.Instance.ZoneAt(here))}";
            }

            if (promptLabel != null)
                promptLabel.text = gm.UIBlocking ? "" : (interaction != null ? interaction.Prompt : "");

            if (_messageTimer > 0f)
            {
                _messageTimer -= Time.deltaTime;
                if (_messageTimer <= 0f && messageLabel != null) messageLabel.text = "";
            }
        }

        void RefreshHud()
        {
            var p = GameManager.Instance.Progress;
            if (coinsLabel != null) coinsLabel.text = $"{p.Coins} xu";
            if (holdLabel != null) holdLabel.text = $"Giỏ {p.Hold.Count}/{p.Capacity}";
        }

        public void ShowMessage(string message) => ShowDialogue(null, message);

        /// <summary>A line of speech. A null speaker means the game itself is talking.</summary>
        public void ShowDialogue(string speaker, string message)
        {
            if (dialogue != null)
            {
                dialogue.Show(speaker, message);
                return;
            }

            // No box built (an older scene): fall back to the single HUD line.
            if (messageLabel == null) return;
            messageLabel.text = string.IsNullOrEmpty(speaker) ? message : $"{speaker}: {message}";
            _messageTimer = 3f;
        }

        public void OpenShop()
        {
            CloseAll();
            shopPanel.SetActive(true);
            shop.Refresh();
            GameManager.Instance.SetUIBlocking(true);
            GameEvents.RaisePanelOpened("shop");
        }

        public void ToggleInventory()
        {
            bool open = !inventoryPanel.activeSelf;
            CloseAll();
            if (open)
            {
                inventoryPanel.SetActive(true);
                inventory.Refresh();
            }
            GameManager.Instance.SetUIBlocking(open);
            if (open) GameEvents.RaisePanelOpened("inventory"); else GameEvents.RaisePanelClosed();
        }

        public void ToggleJournal()
        {
            bool open = !journalPanel.activeSelf;
            CloseAll();
            if (open)
            {
                journalPanel.SetActive(true);
                journal.Refresh();
            }
            GameManager.Instance.SetUIBlocking(open);
            if (open) GameEvents.RaisePanelOpened("journal"); else GameEvents.RaisePanelClosed();
        }

        public void TogglePause()
        {
            // Escape doubles as "back out of whatever is open".
            bool pauseWasOpen = pausePanel.activeSelf;
            if (AnyPanelOpen && !pauseWasOpen)
            {
                CloseAll();
                GameManager.Instance.SetUIBlocking(false);
                GameEvents.RaisePanelClosed();
                return;
            }

            bool open = !pauseWasOpen;
            CloseAll();
            pausePanel.SetActive(open);
            GameManager.Instance.SetUIBlocking(open);
            if (open) GameEvents.RaisePanelOpened("pause"); else GameEvents.RaisePanelClosed();
        }

        public void CloseAll()
        {
            shopPanel.SetActive(false);
            journalPanel.SetActive(false);
            pausePanel.SetActive(false);
            inventoryPanel.SetActive(false);
            foreach (var p in _extraPanels) if (p != null) p.SetActive(false);
        }

        public void CloseAllAndResume()
        {
            CloseAll();
            GameManager.Instance.SetUIBlocking(false);
            GameEvents.RaisePanelClosed();
        }
    }
}
