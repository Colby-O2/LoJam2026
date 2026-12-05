using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Horology
{
    public class WatchTicketPaper : MonoBehaviour
    {
        [Header("Placement")]
        [SerializeField, Range(0.0f, 1.0f)] private float _centerU = 0.5f;
        [SerializeField, Range(0.15f, 1.0f)] private float _paperWidthU = 0.34f;
        [SerializeField, Range(0.15f, 1.0f)] private float _paperHeightV = 0.46f;
        [SerializeField, Range(0.01f, 1.0f)] private float _peekTopV = 0.045f;
        [SerializeField, Range(-0.50f, 0.50f)] private float _raisedBottomV = 0.0f;

        [Header("Surface")]
        [SerializeField] private float _idleHeightOffSurface = 0.02f;
        [SerializeField] private float _raisedHeightOffSurface = 0.55f;
        [SerializeField] private float _paperThickness = 0.012f;
        [SerializeField, Range(0.0f, 0.04f)] private float _borderFraction = 0.016f;

        [Header("Animation")]
        [SerializeField] private float _slideSpeed = 14.0f;
        [SerializeField] private float _unhoverGraceSeconds = 0.08f;

        [Header("Style")]
        [SerializeField] private TMP_FontAsset _fontAsset;
        [SerializeField] private Material _paperMaterialOverride;

        [Header("Palette")]
        [SerializeField] private Color _paperColor = new Color(0.66f, 0.56f, 0.35f, 1.0f);
        [SerializeField] private Color _borderColor = new Color(0.12f, 0.06f, 0.03f, 1.0f);
        [SerializeField] private Color _headerBandColor = new Color(0.36f, 0.09f, 0.07f, 1.0f);
        [SerializeField] private Color _repairedHeaderBandColor = new Color(0.22f, 0.32f, 0.15f, 1.0f);
        [SerializeField] private Color _inkColor = new Color(0.13f, 0.07f, 0.04f, 1.0f);
        [SerializeField] private Color _headerTextColor = new Color(0.86f, 0.75f, 0.50f, 1.0f);

        private WorkbenchSurface _surface;
        private Camera _camera;

        private Transform _paperRoot;
        private Transform _borderBack;
        private Transform _paperBody;
        private Transform _headerBand;
        private Material _paperMaterial;
        private Material _borderMaterial;
        private Material _headerBandMaterial;
        private BoxCollider _paperCollider;

        private TextMeshPro _headerText;
        private TextMeshPro _bodyText;

        private WatchTicketSO _activeTicket;
        private WatchController _activeWatch;
        private WatchDiagnosticReport _activeReport;

        private float _hoverBlend;
        private float _unhoverTimer;
        private float _statusRefreshTimer;
        private bool _isHovered;
        private bool _isHeaderRepaired;
        private bool _enableInput = false;

        public bool EnableInput
        {
            get => _enableInput;
            set
            {
                if (_enableInput == value) return;
                _enableInput = value;

                if (!_enableInput)
                {
                    _isHovered = false;
                }
            }
        }

        public bool IsHovered => _isHovered;
        public bool HasTicket => _activeTicket != null;

        public void Initialize(WorkbenchSurface surface, Camera alignmentCamera)
        {
            _surface = surface;
            _camera = alignmentCamera != null ? alignmentCamera : Camera.main;

            if (_paperRoot == null)
            {
                BuildPaperMesh();
            }

            SetVisible(_activeTicket != null);
            UpdatePaperPose();
        }

        public void SetTicket(WatchTicketSO ticket, WatchController watch, WatchDiagnosticReport report)
        {
            _activeTicket = ticket;
            _activeWatch = watch;
            _activeReport = report;
            _hoverBlend = 0.0f;
            _isHovered = false;
            _unhoverTimer = 0.0f;
            _statusRefreshTimer = 0.0f;

            if (_paperRoot == null) BuildPaperMesh();

            SetVisible(ticket != null);
            RefreshTicketText();
            UpdatePaperPose();
        }

        public void ClearTicket()
        {
            _activeTicket = null;
            _activeWatch = null;
            _activeReport = null;
            _hoverBlend = 0.0f;
            _isHovered = false;
            _unhoverTimer = 0.0f;

            SetVisible(false);
        }

        private void OnDestroy()
        {
            if (_paperMaterial != null) Destroy(_paperMaterial);
            if (_borderMaterial != null) Destroy(_borderMaterial);
            if (_headerBandMaterial != null) Destroy(_headerBandMaterial);
        }

        private void LateUpdate()
        {
            if (_paperRoot == null || !_paperRoot.gameObject.activeSelf || _surface == null) return;

            if (_camera == null)
            {
                _camera = Camera.main;
                if (_camera == null) return;
            }

            UpdateHoverState();

            float targetBlend = _isHovered ? 1.0f : 0.0f;
            float lerpFactor = 1.0f - Mathf.Exp(-_slideSpeed * Time.unscaledDeltaTime);
            _hoverBlend = Mathf.Lerp(_hoverBlend, targetBlend, lerpFactor);
            if (Mathf.Abs(_hoverBlend - targetBlend) < 0.001f) _hoverBlend = targetBlend;

            UpdatePaperPose();

            if (_activeWatch != null && _activeReport != null)
            {
                _statusRefreshTimer += Time.unscaledDeltaTime;
                if (_statusRefreshTimer >= 0.35f)
                {
                    _statusRefreshTimer = 0.0f;
                    RefreshTicketText();
                }
            }
        }

        private void UpdateHoverState()
        {
            if (!_enableInput) return;

            Mouse mouse = Mouse.current;
            if (mouse == null || _paperCollider == null)
            {
                _isHovered = false;
                return;
            }

            Ray ray = _camera.ScreenPointToRay(mouse.position.ReadValue());
            bool hit = _paperCollider.Raycast(ray, out _, 100.0f);

            if (hit)
            {
                _isHovered = true;
                _unhoverTimer = _unhoverGraceSeconds;
            }
            else if (_unhoverTimer > 0.0f)
            {
                _unhoverTimer -= Time.unscaledDeltaTime;
                if (_unhoverTimer <= 0.0f) _isHovered = false;
            }
            else
            {
                _isHovered = false;
            }
        }

        private void UpdatePaperPose()
        {
            if (_surface == null || _paperRoot == null) return;

            float heightOffSurface = Mathf.Lerp(_idleHeightOffSurface, _raisedHeightOffSurface, _hoverBlend);
            float idleCenterV = _peekTopV - (_paperHeightV * 0.5f);
            float raisedCenterV = _raisedBottomV + (_paperHeightV * 0.5f);
            float currentCenterV = Mathf.Lerp(idleCenterV, raisedCenterV, _hoverBlend);

            float uMin = _centerU - (_paperWidthU * 0.5f);
            float uMax = _centerU + (_paperWidthU * 0.5f);
            float vMin = currentCenterV - (_paperHeightV * 0.5f);
            float vMax = currentCenterV + (_paperHeightV * 0.5f);

            Vector3 bl = _surface.ViewportToLocal(transform, _camera, uMin, vMin, heightOffSurface);
            Vector3 tr = _surface.ViewportToLocal(transform, _camera, uMax, vMax, heightOffSurface);

            float paperW = Mathf.Max(0.05f, Mathf.Abs(tr.x - bl.x));
            float paperH = Mathf.Max(0.05f, Mathf.Abs(tr.y - bl.y));
            Vector3 centerLocal = 0.5f * (bl + tr);

            _paperRoot.localPosition = centerLocal;
            _paperRoot.localRotation = Quaternion.identity;

            float borderPad = Mathf.Min(paperW, paperH) * _borderFraction;
            _borderBack.localPosition = new Vector3(0.0f, 0.0f, _paperThickness * 0.25f);
            _borderBack.localScale = new Vector3(paperW + borderPad * 2.0f, paperH + borderPad * 2.0f, _paperThickness);

            _paperBody.localPosition = Vector3.zero;
            _paperBody.localScale = new Vector3(paperW, paperH, _paperThickness);
            _paperCollider.size = new Vector3(paperW + borderPad * 2.0f, paperH + borderPad * 2.0f, Mathf.Max(_paperThickness * 2.5f, 0.06f));

            float topY = paperH * 0.5f;
            float contentW = paperW * 0.84f;
            float headerH = paperH * 0.145f;
            float frontZ = -(_paperThickness * 0.5f) - 0.0015f;

            float headerCenterY = topY - (headerH * 0.5f);
            _headerBand.localPosition = new Vector3(0.0f, headerCenterY, frontZ * 0.5f);
            _headerBand.localScale = new Vector3(paperW, headerH, _paperThickness * 0.55f);

            _headerText.rectTransform.localPosition = new Vector3(0.0f, headerCenterY, frontZ - 0.001f);
            _headerText.rectTransform.sizeDelta = new Vector2(paperW * 0.90f, headerH * 0.85f);
            _headerText.fontSizeMin = headerH * 2.0f;
            _headerText.fontSizeMax = headerH * 5.0f;

            float bodyTopY = topY - headerH - (paperH * 0.055f);
            float bodyBottomY = -topY + (paperH * 0.05f);
            float bodyH = Mathf.Max(0.05f, bodyTopY - bodyBottomY);
            float bodyCenterY = 0.5f * (bodyTopY + bodyBottomY);

            _bodyText.rectTransform.localPosition = new Vector3(0.0f, bodyCenterY, frontZ - 0.001f);
            _bodyText.rectTransform.sizeDelta = new Vector2(contentW, bodyH);
            _bodyText.fontSize = paperH * 0.52f;
        }

        private void RefreshTicketText()
        {
            if (_headerText == null || _bodyText == null) return;

            if (_activeTicket == null)
            {
                _headerText.text = string.Empty;
                _bodyText.text = string.Empty;
                UpdateHeaderColor(repaired: false);
                return;
            }

            bool isRepaired = _activeWatch != null && _activeReport != null && _activeReport.AreAllIssuesFixed(_activeWatch);
            bool isAssembled = AreAllPartsInstalled(_activeWatch);
            UpdateHeaderColor(isRepaired);

            string title = !string.IsNullOrEmpty(_activeTicket.Ticket.Title)
                ? _activeTicket.Ticket.Title
                : $"Ticket #{_activeTicket.Ticket.TicketNumber}";

            _headerText.text = title.ToUpperInvariant();

            StringBuilder sb = new StringBuilder();
            if (_activeReport != null)
            {
                if (_activeReport.Complaints.Count == 0)
                {
                    sb.AppendLine("<i>\"No complaints left by the customer.\"</i>");
                }
                else
                {
                    for (int i = 0; i < _activeReport.Complaints.Count; i++)
                    {
                        WatchCustomerComplaint c = _activeReport.Complaints[i];
                        bool isFixed = _activeWatch != null && c.CheckFixed(_activeWatch);
                        string line = c.Description.Trim();
                        if (!line.EndsWith(".") && !line.EndsWith("!") && !line.EndsWith("?"))
                        {
                            line += ".";
                        }

                        if (isFixed)
                        {
                            sb.AppendLine($"<color=#594B33><i><s>\"{line}\"</s></i></color>");
                        }
                        else
                        {
                            sb.AppendLine($"<i>\"{line}\"</i>");
                        }
                    }
                }

                if (isRepaired)
                {
                    sb.AppendLine();
                    if (!isAssembled)
                    {
                        sb.Append("<align=\"center\"><color=#63220E><b>[ REASSEMBLE BEFORE RETURN ]</b></color></align>");
                    }
                    else
                    {
                        sb.Append("<align=\"center\"><color=#1D3B16><b>[ READY FOR RETURN ]</b></color></align>");
                    }
                }
            }
            else
            {
                sb.AppendLine("<i>\"Inspect the movement for faults.\"</i>");
            }

            _bodyText.text = sb.ToString();
        }

        private void UpdateHeaderColor(bool repaired)
        {
            if (_headerBandMaterial == null) return;
            if (_isHeaderRepaired == repaired) return;

            _isHeaderRepaired = repaired;
            SetMaterialColor(_headerBandMaterial, repaired ? _repairedHeaderBandColor : _headerBandColor);
        }

        private static bool AreAllPartsInstalled(WatchController watch)
        {
            if (watch == null || watch.Slots == null) return true;

            for (int i = 0; i < watch.Slots.Count; i++)
            {
                WatchSlot slot = watch.Slots[i];
                if (slot != null && !slot.IsOccupied) return false;
            }

            return true;
        }

        private void BuildPaperMesh()
        {
            GameObject rootObj = new GameObject("TicketPaperVisual");
            rootObj.transform.SetParent(transform, false);
            _paperRoot = rootObj.transform;

            _paperCollider = rootObj.AddComponent<BoxCollider>();

            GameObject borderObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            borderObj.name = "PaperBorder";
            borderObj.transform.SetParent(_paperRoot, false);
            Destroy(borderObj.GetComponent<Collider>());
            _borderMaterial = ApplyColor(borderObj, _borderColor);
            _borderBack = borderObj.transform;

            GameObject bodyObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bodyObj.name = "PaperSheet";
            bodyObj.transform.SetParent(_paperRoot, false);
            Destroy(bodyObj.GetComponent<Collider>());
            _paperMaterial = ApplyColor(bodyObj, _paperColor);
            _paperBody = bodyObj.transform;

            GameObject bandObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bandObj.name = "HeaderBand";
            bandObj.transform.SetParent(_paperRoot, false);
            Destroy(bandObj.GetComponent<Collider>());
            _headerBandMaterial = ApplyColor(bandObj, _headerBandColor);
            _isHeaderRepaired = false;
            _headerBand = bandObj.transform;

            _headerText = CreateText("HeaderText", _paperRoot, TextAlignmentOptions.CenterGeoAligned, FontStyles.Bold, _headerTextColor);
            _headerText.textWrappingMode = TextWrappingModes.NoWrap;
            _headerText.enableAutoSizing = true;
            _headerText.margin = Vector4.zero;

            _bodyText = CreateText("BodyText", _paperRoot, TextAlignmentOptions.TopLeft, FontStyles.Normal, _inkColor);
            _bodyText.paragraphSpacing = 18.0f;
            _bodyText.lineSpacing = 6.0f;
        }

        private void SetVisible(bool visible)
        {
            if (_paperRoot != null) _paperRoot.gameObject.SetActive(visible);
        }

        private TextMeshPro CreateText(
            string name,
            Transform parent,
            TextAlignmentOptions alignment,
            FontStyles style,
            Color color)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);

            TextMeshPro tmp = obj.AddComponent<TextMeshPro>();
            if (_fontAsset != null) tmp.font = _fontAsset;
            tmp.alignment = alignment;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.richText = true;
            return tmp;
        }

        private Material ApplyColor(GameObject obj, Color color)
        {
            Renderer r = obj.GetComponent<Renderer>();
            if (r == null) return null;

            Material mat;
            if (_paperMaterialOverride != null)
            {
                mat = new Material(_paperMaterialOverride);
            }
            else
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit")
                    ?? Shader.Find("Unlit/Color")
                    ?? Shader.Find("Standard");
                mat = new Material(shader);
            }

            SetMaterialColor(mat, color);
            r.sharedMaterial = mat;
            return mat;
        }

        private static void SetMaterialColor(Material mat, Color color)
        {
            if (mat == null) return;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            else if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            else mat.color = color;
        }
    }
}