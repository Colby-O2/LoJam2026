using System;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Horology
{
    public class WatchBootstrapper : MonoBehaviour
    {
        [Header("Startup")]
        [SerializeField] private bool _loadOnStart = true;
        [SerializeField] private WatchTicketSO _startingTicket;
        [SerializeField] private WatchConfigSO _watchConfig;
        [SerializeField] private WatchAudioProfileSO _audioProfile;
        [SerializeField] private WatchComplaintCatalogSO _complaintCatalog;
        [SerializeField] private WatchWorkbench _workbench;
        [SerializeField] private WatchType _fallbackType = WatchType.Stopwatch;
        [SerializeField] private uint _fallbackSeed = 46;

        [Header("Diagnostics & Switch Test")]
        [SerializeField] private bool _enableDiagnosticsTest = true;
        [SerializeField] private bool _enableSwitchKey = true;
        [SerializeField] private Key _switchWatchKey = Key.F8;
        [SerializeField] private Key _unloadWatchKey = Key.F7;
        [SerializeField] private WatchTicketSO[] _testTickets;

        private WatchTicketSO _activeTicket;
        private WatchDiagnosticReport _activeReport;
        private bool[] _lastFaultFixed;
        private bool[] _lastComplaintFixed;
        private float _pollTimer;
        private bool _hasLoadedWatch;
        private int _testTicketIndex;
        private int _nextProceduralTicketNumber = 101;

        public WatchWorkbench Workbench => _workbench;
        public WatchController ActiveWatch => _workbench != null ? _workbench.ActiveWatch : null;
        public WatchTicketSO ActiveTicket => _activeTicket;
        public WatchDiagnosticReport ActiveReport => _activeReport;

        public event Action<WatchTicketSO, WatchController, WatchDiagnosticReport> OnTicketLoaded;
        public event Action OnWatchUnloaded;

        private void Start()
        {
            EnsureWorkbench();

            if (!_loadOnStart || _hasLoadedWatch) return;

            if (_startingTicket != null)
            {
                LoadTicket(_startingTicket);
            }
            else
            {
                LoadFallbackConfig();
            }
        }

        public void UnloadCurrentWatch(bool destroyWatch = true)
        {
            _activeTicket = null;
            _activeReport = null;
            _lastFaultFixed = null;
            _lastComplaintFixed = null;

            if (_workbench != null && _workbench.ActiveWatch != null)
            {
                _workbench.Tools?.PutDownAllTools();
                _workbench.UnmountWatch(destroyWatch);
                OnWatchUnloaded?.Invoke();
            }
        }

        public WatchController LoadTicket(WatchTicketSO ticket, bool destroyPrevious = true)
        {
            EnsureWorkbench();
            UnloadCurrentWatch(destroyPrevious);
            _hasLoadedWatch = true;

            if (ticket == null)
            {
                Debug.LogWarning("[WatchBootstrapper] LoadTicket called with a null ticket.");
                return null;
            }

            if (ticket.WatchConfig == null)
            {
                ticket.PopulateProcedurally();
            }

            WatchController watch = _workbench.SpawnAndMountWatch(ticket.WatchConfig, _audioProfile, destroyPrevious);

            if (watch == null) return null;

            ticket.ApplyDamagesToWatch(watch);

            _activeTicket = ticket;
            _activeReport = watch.CaptureInitialDiagnostics(_complaintCatalog);
            _workbench.SetActiveTicket(_activeTicket, _activeReport);
            ResetDiagnosticsPolling(_activeReport);

            if (_enableDiagnosticsTest)
            {
                LogDiagnosticSnapshot($"LOADED {ticket.Ticket.Title}", watch, _activeReport);
            }

            OnTicketLoaded?.Invoke(_activeTicket, watch, _activeReport);
            return watch;
        }

        public WatchController LoadNewProceduralTicket(int ticketNumber, WatchTicketGenerator generator = null)
        {
            WatchTicketSO runtimeTicket = WatchTicketSO.CreateProceduralRuntime(ticketNumber, generator);
            return LoadTicket(runtimeTicket);
        }

        private void SwitchToNextTestWatch()
        {
            if (_testTickets != null && _testTickets.Length > 0)
            {
                WatchTicketSO next = _testTickets[_testTicketIndex % _testTickets.Length];
                _testTicketIndex = (_testTicketIndex + 1) % _testTickets.Length;
                LoadTicket(next);
            }
            else
            {
                LoadNewProceduralTicket(_nextProceduralTicketNumber++);
            }
        }

        private void LoadFallbackConfig()
        {
            WatchConfigSO cfg = _watchConfig;
            if (cfg == null)
            {
                cfg = WatchConfigSO.CreateRuntimePreset(_fallbackType, _fallbackSeed);
                cfg.StartWithPanelsInstalled = true;
                cfg.IntermediateWheels = 4;
                cfg.PillarCount = 4;
            }

            UnloadCurrentWatch(destroyWatch: true);
            _hasLoadedWatch = true;

            WatchController watch = _workbench.SpawnAndMountWatch(cfg, _audioProfile, destroyPrevious: true);
            if (watch == null) return;

            _activeReport = watch.CaptureInitialDiagnostics(_complaintCatalog);
            ResetDiagnosticsPolling(_activeReport);

            if (_enableDiagnosticsTest)
            {
                LogDiagnosticSnapshot("INITIAL FALLBACK", watch, _activeReport);
            }
        }

        private void EnsureWorkbench()
        {
            if (_workbench != null) return;

            GameObject wbObj = new GameObject("WatchWorkbench");
            wbObj.transform.SetParent(transform, false);
            _workbench = wbObj.AddComponent<WatchWorkbench>();
        }

        private void ResetDiagnosticsPolling(WatchDiagnosticReport report)
        {
            if (report == null)
            {
                _lastFaultFixed = null;
                _lastComplaintFixed = null;
                return;
            }

            _lastFaultFixed = new bool[report.Faults.Count];
            _lastComplaintFixed = new bool[report.Complaints.Count];
            _pollTimer = 0.0f;
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;

            if (_enableSwitchKey && kb != null)
            {
                if (_switchWatchKey != Key.None && kb[_switchWatchKey].wasPressedThisFrame)
                {
                    SwitchToNextTestWatch();
                    return;
                }

                if (_unloadWatchKey != Key.None && kb[_unloadWatchKey].wasPressedThisFrame)
                {
                    UnloadCurrentWatch();
                    Debug.Log("[WatchBootstrapper] Unloaded active watch.");
                    return;
                }
            }

            if (!_enableDiagnosticsTest || _activeReport == null || ActiveWatch == null) return;

            if (kb != null && kb.f9Key.wasPressedThisFrame)
            {
                string title = _activeTicket != null ? _activeTicket.Ticket.Title : "ACTIVE WATCH";
                LogDiagnosticSnapshot($"CHECK", ActiveWatch, _activeReport);
            }

            _pollTimer += Time.deltaTime;
            if (_pollTimer < 0.35f) return;
            _pollTimer = 0.0f;

            bool anyChanged = false;

            for (int i = 0; i < _activeReport.Faults.Count; i++)
            {
                WatchFaultEntry fault = _activeReport.Faults[i];
                bool isFixed = fault.CheckFixed(ActiveWatch);
                if (isFixed != _lastFaultFixed[i])
                {
                    _lastFaultFixed[i] = isFixed;
                    anyChanged = true;
                    Debug.Log($"[DiagTest] Component {(isFixed ? "FIXED" : "RE-BROKEN")}: {fault.PartName} ({fault.FaultKind})");
                }
            }

            for (int i = 0; i < _activeReport.Complaints.Count; i++)
            {
                WatchCustomerComplaint complaint = _activeReport.Complaints[i];
                bool isFixed = complaint.CheckFixed(ActiveWatch);
                if (isFixed != _lastComplaintFixed[i])
                {
                    _lastComplaintFixed[i] = isFixed;
                    anyChanged = true;
                    Debug.Log($"[DiagTest] Complaint {(isFixed ? "RESOLVED" : "ACTIVE")}: [{complaint.Symptom}] \"{complaint.Description}\"");
                }
            }

            if (anyChanged && _activeReport.AreAllIssuesFixed(ActiveWatch))
            {
                Debug.Log("[DiagTest] ALL INITIAL ISSUES & COMPLAINTS FIXED!");
            }
        }

        private static void LogDiagnosticSnapshot(string label, WatchController watch, WatchDiagnosticReport report)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine($"Watch Diagnostics: {label} ({report.WatchType})");
            sb.AppendLine($"Complaints ({report.Complaints.Count}):");
            for (int i = 0; i < report.Complaints.Count; i++)
            {
                WatchCustomerComplaint c = report.Complaints[i];
                string status = c.CheckFixed(watch) ? "FIXED" : "OPEN";
                sb.AppendLine($"  [{status}] ({c.Symptom}) {c.Description}");
            }

            sb.AppendLine($"Damaged / Jammed Components ({report.Faults.Count}):");
            for (int i = 0; i < report.Faults.Count; i++)
            {
                WatchFaultEntry f = report.Faults[i];
                string status = f.CheckFixed(watch) ? "FIXED" : "BROKEN";
                sb.AppendLine($"  [{status}] {f.PartName} [Slot: {f.SlotName}] -> {f.FaultKind} ({f.Subsystem})");
            }

            sb.Append($"All Fixed: {report.AreAllIssuesFixed(watch)} | Remaining: {report.GetRemainingFaultCount(watch)}");
            Debug.Log(sb.ToString());
        }
    }
}