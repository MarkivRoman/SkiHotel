using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using SkiHotel.UI;

namespace SkiHotel
{
    public partial class EquipmentForm : Form
    {
        private class InventoryItem
        {
            public string Category { get; set; }
            public string SubCategory { get; set; }
            public string ItemName { get; set; }
            public int OriginalQuantity { get; set; }
            public int CurrentQuantity { get; set; }

            public string Key => $"{Category}|{SubCategory}|{ItemName}";
        }

        private List<InventoryItem> allItems = new List<InventoryItem>();
        private string selectedCategory = "";
        private string selectedSubCategory = "ALL";

        private RoundedPanel topToolbar;
        private FlowLayoutPanel categoryPillsPanel;
        private FlowLayoutPanel subCategoryPillsPanel;
        private ModernInputBox txtSearch;
        private FlowLayoutPanel itemsListPanel;

        private RoundedPanel bottomBar;
        private Label lblChangesStatus;
        private ModernButton btnSave;

        public EquipmentForm()
        {
            InitializeComponent();
            Theme.EnableDoubleBuffer(this);
            SetupUI();
            LoadInventoryFromDb();
            LocalizationManager.LanguageChanged += OnLanguageChanged;
            this.FormClosed += (s, e) => LocalizationManager.LanguageChanged -= OnLanguageChanged;
            ApplyLanguage();
        }

        private void SetupUI()
        {
            BackColor = Theme.BgCanvas;
            Font = Theme.FontBody(10f);

            topToolbar = new RoundedPanel
            {
                Dock = DockStyle.Top,
                Size = new Size(900, 114),
                FillColor = Theme.BgCard,
                BorderColor = Theme.Border,
                BorderRadius = 0,
                Padding = new Padding(26, 14, 26, 10)
            };

            categoryPillsPanel = new FlowLayoutPanel
            {
                Location = new Point(26, 14),
                Size = new Size(topToolbar.Width - 340, 42),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = Theme.BgCard,
                WrapContents = false,
                AutoScroll = true
            };

            txtSearch = new ModernInputBox
            {
                Location = new Point(topToolbar.Width - 296, 14),
                Size = new Size(270, 38),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Placeholder = "Search item..."
            };
            txtSearch.InputTextChanged += (s, e) => RenderItems();

            subCategoryPillsPanel = new FlowLayoutPanel
            {
                Location = new Point(26, 64),
                Size = new Size(topToolbar.Width - 52, 38),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = Theme.BgCard,
                WrapContents = false,
                AutoScroll = true
            };

            topToolbar.Controls.Add(categoryPillsPanel);
            topToolbar.Controls.Add(txtSearch);
            topToolbar.Controls.Add(subCategoryPillsPanel);

            itemsListPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                BackColor = Theme.BgCanvas,
                Padding = new Padding(26, 18, 26, 18)
            };
            Theme.EnableDoubleBuffer(itemsListPanel);
            itemsListPanel.Resize += (s, e) => ResizeItemRows();

            bottomBar = new RoundedPanel
            {
                Dock = DockStyle.Bottom,
                Size = new Size(900, 68),
                FillColor = Theme.BgCard,
                BorderColor = Theme.Border,
                BorderRadius = 0
            };

            lblChangesStatus = new Label
            {
                Location = new Point(26, 22),
                AutoSize = true,
                Font = Theme.FontBody(9.5f),
                ForeColor = Theme.TextSecondary,
                Text = "All changes saved"
            };

            btnSave = new ModernButton
            {
                Text = "Save Changes to Database",
                Location = new Point(bottomBar.Width - 266, 14),
                Size = new Size(240, 40),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Variant = ButtonVariant.Success
            };
            btnSave.Click += BtnSave_Click;

            bottomBar.Controls.Add(lblChangesStatus);
            bottomBar.Controls.Add(btnSave);

            Controls.Add(itemsListPanel);
            Controls.Add(topToolbar);
            Controls.Add(bottomBar);
            itemsListPanel.BringToFront();
        }

        private void OnLanguageChanged()
        {
            ApplyLanguage();
        }

        private void ApplyLanguage()
        {
            bool isUk = LocalizationManager.AppLanguage == "uk";
            txtSearch.Placeholder = isUk ? "Пошук спорядження..." : "Search equipment...";
            BuildSubCategoryPills();
            UpdateSaveButtonStatus();
            RenderItems();
        }

        private void LoadInventoryFromDb()
        {
            allItems.Clear();

            using (var conn = Database.GetConnection())
            {
                conn.Open();
                string query = "SELECT Category, SubCategory, ItemName, Quantity FROM EquipmentInventory ORDER BY Id ASC";
                using (var cmd = new SqlCommand(query, conn))
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        int qty = Convert.ToInt32(reader["Quantity"]);
                        allItems.Add(new InventoryItem
                        {
                            Category = reader["Category"].ToString(),
                            SubCategory = reader["SubCategory"].ToString(),
                            ItemName = reader["ItemName"].ToString(),
                            OriginalQuantity = qty,
                            CurrentQuantity = qty
                        });
                    }
                }
            }

            var categories = allItems.Select(x => x.Category).Distinct().ToList();
            if (categories.Count > 0 && !categories.Contains(selectedCategory))
            {
                selectedCategory = categories[0];
            }
            selectedSubCategory = "ALL";

            BuildCategoryPills(categories);
            BuildSubCategoryPills();
            UpdateSaveButtonStatus();
            RenderItems();
        }

        private void BuildCategoryPills(List<string> categories)
        {
            categoryPillsPanel.Controls.Clear();
            foreach (string cat in categories)
            {
                string captured = cat;
                int w = Math.Max(110, TextRenderer.MeasureText(cat, Theme.FontBodyBold(9.5f)).Width + 28);
                ModernButton btn = new ModernButton
                {
                    Text = cat,
                    Size = new Size(w, 36),
                    Margin = new Padding(0, 0, 8, 0),
                    Variant = cat == selectedCategory ? ButtonVariant.Primary : ButtonVariant.Secondary,
                    BorderRadius = 9
                };
                btn.Click += (s, e) =>
                {
                    selectedCategory = captured;
                    selectedSubCategory = "ALL";
                    BuildCategoryPills(categories);
                    BuildSubCategoryPills();
                    RenderItems();
                };
                categoryPillsPanel.Controls.Add(btn);
            }
        }

        private void BuildSubCategoryPills()
        {
            bool isUk = LocalizationManager.AppLanguage == "uk";
            subCategoryPillsPanel.Controls.Clear();

            var subs = allItems
                .Where(x => x.Category == selectedCategory)
                .Select(x => x.SubCategory)
                .Distinct()
                .ToList();

            AddSubPill("ALL", isUk ? "Усі підкатегорії" : "All Subcategories");
            foreach (string sub in subs)
            {
                AddSubPill(sub, sub);
            }
        }

        private void AddSubPill(string key, string label)
        {
            int w = Math.Max(88, TextRenderer.MeasureText(label, Theme.FontSmallBold(9f)).Width + 24);
            ModernButton btn = new ModernButton
            {
                Text = label,
                Size = new Size(w, 30),
                Font = Theme.FontSmallBold(9f),
                Margin = new Padding(0, 2, 8, 0),
                Variant = selectedSubCategory == key ? ButtonVariant.Primary : ButtonVariant.Ghost,
                BorderRadius = 15
            };
            btn.Click += (s, e) =>
            {
                selectedSubCategory = key;
                BuildSubCategoryPills();
                RenderItems();
            };
            subCategoryPillsPanel.Controls.Add(btn);
        }

        private void RenderItems()
        {
            bool isUk = LocalizationManager.AppLanguage == "uk";
            string q = (txtSearch.Text ?? "").Trim().ToLower();

            var query = allItems.Where(x => x.Category == selectedCategory);
            if (selectedSubCategory != "ALL")
            {
                query = query.Where(x => x.SubCategory == selectedSubCategory);
            }
            if (!string.IsNullOrEmpty(q))
            {
                query = allItems.Where(x =>
                    x.ItemName.ToLower().Contains(q) ||
                    x.Category.ToLower().Contains(q) ||
                    x.SubCategory.ToLower().Contains(q));
            }

            var filtered = query.ToList();

            itemsListPanel.SuspendLayout();
            itemsListPanel.Controls.Clear();

            if (filtered.Count == 0)
            {
                Label lblEmpty = new Label
                {
                    Text = isUk ? "Позицій не знайдено." : "No equipment items found.",
                    Font = Theme.FontBody(11f),
                    ForeColor = Theme.TextMuted,
                    AutoSize = true,
                    Padding = new Padding(6, 16, 6, 6)
                };
                itemsListPanel.Controls.Add(lblEmpty);
                itemsListPanel.ResumeLayout();
                return;
            }

            foreach (var item in filtered)
            {
                itemsListPanel.Controls.Add(CreateItemRow(item, isUk));
            }
            ResizeItemRows();
            itemsListPanel.ResumeLayout();
        }

        private void ResizeItemRows()
        {
            int w = Math.Max(720, itemsListPanel.ClientSize.Width - 54);
            foreach (Control c in itemsListPanel.Controls)
            {
                if (c is RoundedPanel) c.Width = w;
            }
        }

        private RoundedPanel CreateItemRow(InventoryItem item, bool isUk)
        {
            int rowW = Math.Max(720, itemsListPanel.ClientSize.Width - 54);
            bool modified = item.CurrentQuantity != item.OriginalQuantity;

            RoundedPanel row = new RoundedPanel
            {
                Size = new Size(rowW, 62),
                FillColor = Theme.BgCard,
                BorderColor = modified ? Theme.Primary : Theme.Border,
                BorderThickness = modified ? 1.5f : 1f,
                BorderRadius = 10,
                Margin = new Padding(0, 0, 0, 8)
            };

            Label lblName = new Label
            {
                Text = item.ItemName,
                Font = Theme.FontBodyBold(10.5f),
                ForeColor = Theme.TextPrimary,
                Location = new Point(18, 11),
                Size = new Size(rowW - 440, 22),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                AutoEllipsis = true
            };

            Label lblSub = new Label
            {
                Text = $"{item.Category} | {item.SubCategory}",
                Font = Theme.FontSmall(8.5f),
                ForeColor = Theme.TextMuted,
                Location = new Point(18, 34),
                Size = new Size(rowW - 440, 18),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                AutoEllipsis = true
            };

            PillBadge stockBadge = new PillBadge
            {
                Location = new Point(rowW - 395, 19),
                Size = new Size(124, 24),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            UpdateStockBadge(stockBadge, item.CurrentQuantity, isUk);

            ModernButton btnMinus = new ModernButton
            {
                Text = "−",
                Location = new Point(rowW - 248, 14),
                Size = new Size(36, 34),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Variant = ButtonVariant.Secondary,
                Font = Theme.FontH2(12f)
            };

            TextBox txtQty = new TextBox
            {
                Text = item.CurrentQuantity.ToString(),
                Location = new Point(rowW - 204, 18),
                Size = new Size(68, 28),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                TextAlign = HorizontalAlignment.Center,
                Font = Theme.FontBodyBold(11f),
                BorderStyle = BorderStyle.FixedSingle,
                ForeColor = Theme.TextPrimary
            };

            ModernButton btnPlus = new ModernButton
            {
                Text = "+",
                Location = new Point(rowW - 128, 14),
                Size = new Size(36, 34),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Variant = ButtonVariant.Secondary,
                Font = Theme.FontH2(12f)
            };

            Label lblModifiedMark = new Label
            {
                Text = modified ? (isUk ? "змінено" : "edited") : "",
                Font = Theme.FontSmallBold(8f),
                ForeColor = Theme.Primary,
                Location = new Point(rowW - 84, 22),
                Size = new Size(68, 18),
                TextAlign = ContentAlignment.MiddleRight,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };

            Action<int> applyNewQty = (newVal) =>
            {
                item.CurrentQuantity = Math.Max(0, newVal);
                if (txtQty.Text != item.CurrentQuantity.ToString())
                    txtQty.Text = item.CurrentQuantity.ToString();
                UpdateStockBadge(stockBadge, item.CurrentQuantity, isUk);
                bool isMod = item.CurrentQuantity != item.OriginalQuantity;
                row.BorderColor = isMod ? Theme.Primary : Theme.Border;
                row.BorderThickness = isMod ? 1.5f : 1f;
                row.Invalidate();
                lblModifiedMark.Text = isMod ? (isUk ? "змінено" : "edited") : "";
                UpdateSaveButtonStatus();
            };

            btnMinus.Click += (s, e) => applyNewQty(item.CurrentQuantity - 1);
            btnPlus.Click += (s, e) => applyNewQty(item.CurrentQuantity + 1);
            txtQty.TextChanged += (s, e) =>
            {
                if (int.TryParse(txtQty.Text.Trim(), out int val))
                {
                    if (val < 0) val = 0;
                    item.CurrentQuantity = val;
                    UpdateStockBadge(stockBadge, val, isUk);
                    bool isMod = item.CurrentQuantity != item.OriginalQuantity;
                    row.BorderColor = isMod ? Theme.Primary : Theme.Border;
                    row.BorderThickness = isMod ? 1.5f : 1f;
                    row.Invalidate();
                    lblModifiedMark.Text = isMod ? (isUk ? "змінено" : "edited") : "";
                    UpdateSaveButtonStatus();
                }
            };

            row.Controls.Add(lblName);
            row.Controls.Add(lblSub);
            row.Controls.Add(stockBadge);
            row.Controls.Add(btnMinus);
            row.Controls.Add(txtQty);
            row.Controls.Add(btnPlus);
            row.Controls.Add(lblModifiedMark);

            return row;
        }

        private void UpdateStockBadge(PillBadge badge, int qty, bool isUk)
        {
            if (qty <= 0)
            {
                badge.PillBackColor = Theme.DangerSoft;
                badge.PillForeColor = Theme.Danger;
                badge.Text = isUk ? "Відсутнє (0)" : "Out of Stock (0)";
            }
            else if (qty <= 3)
            {
                badge.PillBackColor = Theme.WarningSoft;
                badge.PillForeColor = Theme.Warning;
                badge.Text = isUk ? $"Обмежено ({qty})" : $"Low Stock ({qty})";
            }
            else
            {
                badge.PillBackColor = Theme.SuccessSoft;
                badge.PillForeColor = Theme.Success;
                badge.Text = isUk ? $"У наявності ({qty})" : $"In Stock ({qty})";
            }
        }

        private void UpdateSaveButtonStatus()
        {
            bool isUk = LocalizationManager.AppLanguage == "uk";
            int changedCount = allItems.Count(x => x.CurrentQuantity != x.OriginalQuantity);

            if (changedCount > 0)
            {
                lblChangesStatus.Text = isUk
                    ? $"Незбережених змін: {changedCount}"
                    : $"Unsaved changes: {changedCount} item(s)";
                lblChangesStatus.ForeColor = Theme.Primary;
                btnSave.Text = isUk
                    ? $"Зберегти зміни ({changedCount})"
                    : $"Save Changes ({changedCount})";
            }
            else
            {
                lblChangesStatus.Text = isUk
                    ? $"Усього позицій на складі: {allItems.Count}"
                    : $"Total inventory items: {allItems.Count}";
                lblChangesStatus.ForeColor = Theme.TextSecondary;
                btnSave.Text = isUk ? "Зберегти в базу даних" : "Save to Database";
            }
        }

        private void BtnSave_Click(object sender, EventArgs e)
        {
            bool isUk = LocalizationManager.AppLanguage == "uk";

            using (var conn = Database.GetConnection())
            {
                conn.Open();
                foreach (var item in allItems)
                {
                    if (item.CurrentQuantity == item.OriginalQuantity) continue;

                    string updateQuery = @"
                        UPDATE EquipmentInventory 
                        SET Quantity = @Qty 
                        WHERE Category = @Cat AND SubCategory = @Sub AND ItemName = @Name";

                    using (var cmd = new SqlCommand(updateQuery, conn))
                    {
                        cmd.Parameters.AddWithValue("@Qty", item.CurrentQuantity);
                        cmd.Parameters.AddWithValue("@Cat", item.Category);
                        cmd.Parameters.AddWithValue("@Sub", item.SubCategory);
                        cmd.Parameters.AddWithValue("@Name", item.ItemName);
                        cmd.ExecuteNonQuery();
                    }
                }
            }

            MessageBox.Show(
                isUk ? "Дані інвентарю оновлено та збережено в базі даних." : "Inventory records have been updated and saved to the database.",
                isUk ? "Збереження завершено" : "Saved",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information
            );

            LoadInventoryFromDb();
        }

        private void EquipmentForm_Load(object sender, EventArgs e) { }
    }
}