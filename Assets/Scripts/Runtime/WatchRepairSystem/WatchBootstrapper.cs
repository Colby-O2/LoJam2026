using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Horology
{
    public class WatchBootstrapper : MonoBehaviour
    {
        [SerializeField] private WatchConfigSO _watchConfig;
        [SerializeField] private WatchAudioProfileSO _audioProfile;
        [SerializeField] private WatchComplaintCatalogSO _complaintCatalog;
        [SerializeField] private WatchWorkbench _workbench;
        [SerializeField] private WatchType _fallbackType = WatchType.Stopwatch;
        [SerializeField] private uint _fallbackSeed = 46;

        [Header("Diagnostics Test")]
        [SerializeField] private bool _enableDiagnosticsTest = true;
        [SerializeField] private int _testStartingDebrisCount = 1;

        private WatchDiagnosticReport _intakeReport;
        private bool[] _lastFaultFixed;
        private bool[] _lastComplaintFixed;
        private float _pollTimer;

        public WatchController ActiveWatch => _workbench != null ? _workbench.ActiveWatch : null;

        private void Start()
        {
            if (_workbench == null)
            {
                GameObject wbObj = new GameObject("WatchWorkbench");
                wbObj.transform.SetParent(transform, false);
                _workbench = wbObj.AddComponent<WatchWorkbench>();
            }

            WatchConfigSO cfg = _watchConfig;
            if (cfg == null)
            {
                cfg = WatchConfigSO.CreateRuntimePreset(_fallbackType, _fallbackSeed);
                cfg.StartWithPanelsInstalled = true;
                cfg.IntermediateWheels = 4;
                cfg.PillarCount = 4;
            }

            WatchController watch = _workbench.SpawnAndMountWatch(cfg, _audioProfile);

            watch.SetManualError("MainspringBarrel", WatchFaultKind.SnappedSpring);
            watch.SetManualError("EscapeWheel", WatchFaultKind.JammedByDebris);
            watch.SetManualError("Crown", WatchFaultKind.LooseMechanism);
            watch.SetManualError("TrainWheel_0", WatchFaultKind.MissingTeeth, missingToothAngle: 1.2f);

            if (watch != null && _enableDiagnosticsTest)
            {
                _intakeReport = watch.CaptureInitialDiagnostics(_complaintCatalog);
                _lastFaultFixed = new bool[_intakeReport.Faults.Count];
                _lastComplaintFixed = new bool[_intakeReport.Complaints.Count];

                LogDiagnosticSnapshot("INITIAL", watch, _intakeReport);
            }
        }

        private void Update()
        {
            if (!_enableDiagnosticsTest || _intakeReport == null || ActiveWatch == null) return;

            if (Keyboard.current != null && Keyboard.current.f9Key.wasPressedThisFrame)
            {
                LogDiagnosticSnapshot("CHECK", ActiveWatch, _intakeReport);
            }

            _pollTimer += Time.deltaTime;
            if (_pollTimer < 0.35f) return;
            _pollTimer = 0.0f;

            bool anyChanged = false;

            for (int i = 0; i < _intakeReport.Faults.Count; i++)
            {
                WatchFaultEntry fault = _intakeReport.Faults[i];
                bool isFixed = fault.CheckFixed(ActiveWatch);
                if (isFixed != _lastFaultFixed[i])
                {
                    _lastFaultFixed[i] = isFixed;
                    anyChanged = true;
                    Debug.Log($"Component {(isFixed ? "FIXED" : "RE-BROKEN")}: {fault.PartName} ({fault.FaultKind})");
                }
            }

            for (int i = 0; i < _intakeReport.Complaints.Count; i++)
            {
                WatchCustomerComplaint complaint = _intakeReport.Complaints[i];
                bool isFixed = complaint.CheckFixed(ActiveWatch);
                if (isFixed != _lastComplaintFixed[i])
                {
                    _lastComplaintFixed[i] = isFixed;
                    anyChanged = true;
                    Debug.Log($"Complaint {(isFixed ? "RESOLVED" : "ACTIVE")}: [{complaint.Symptom}] \"{complaint.Description}\"");
                }
            }

            if (anyChanged && _intakeReport.AreAllIssuesFixed(ActiveWatch))
            {
                Debug.Log("ALL INITIAL ISSUES FIXED!");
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

            sb.AppendLine($"Damaged Components ({report.Faults.Count}):");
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