using Avalonia.Controls;
using Avalonia.Interactivity;
using System;
using System.Collections.Generic;
using System.ComponentModel;

namespace mage
{
    public partial class FormPatches : Window
    {
        public struct PatchItem
        {
            public string patchName;
            public string description;
            public string author;
        }

        /// <summary>One row of the list (the WinForms ListViewItem with its two sub items)</summary>
        public class PatchRow : INotifyPropertyChanged
        {
            private string applied = "";
            public string Description { get; set; }
            public string Author { get; set; }
            public string Applied
            {
                get => applied;
                set { applied = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Applied))); }
            }
            public event PropertyChangedEventHandler PropertyChanged;
        }

        // fields
        private List<PatchItem> patchList;
        private readonly List<PatchRow> rows = new();

        // constructor
        public FormPatches()
        {
            InitializeComponent();

            InitializeList();
        }

        private void InitializeList()
        {
            // read resource file
            string[] patchFile = Version.PatchList;
            patchList = new List<PatchItem>(patchFile.Length);

            foreach (string line in patchFile)
            {
                string[] items = line.Split(',');

                PatchItem pi;
                pi.patchName = items[0];
                pi.description = items[1];
                pi.author = items[2];
                patchList.Add(pi);
            }

            // add patches to list view (description, author and whether the patch is applied)
            foreach (PatchItem pi in patchList)
            {
                PatchRow row = new PatchRow { Description = pi.description, Author = pi.author };

                // check if applied or not
                byte[] data = GetPatchData(pi.patchName);
                // PORT-NOTE: the original skipped the "Applied" cell (and shifted the following author cells) when a patch resource was missing.
                if (data != null)
                {
                    Patch p = new Patch(data);
                    row.Applied = p.IsApplied() ? "Yes" : "No";
                }
                rows.Add(row);
            }
            listView_patches.ItemsSource = rows;
        }

        private static byte[] GetPatchData(string patchName)
        {
            try
            {
                return (byte[])Properties.Resources.ResourceManager.GetObject(patchName);
            }
            catch { return null; }
        }

        private void listView_patches_SelectedIndexChanged(object sender, SelectionChangedEventArgs e)
        {
            button_apply.IsEnabled = listView_patches.SelectedIndex >= 0;
        }

        private void button_apply_Click(object sender, RoutedEventArgs e)
        {
            int index = listView_patches.SelectedIndex;
            if (index < 0) return;
            byte[] data = GetPatchData(patchList[index].patchName);
            if (data == null) return;
            Patch p = new Patch(data);
            p.Apply();

            rows[index].Applied = "Yes";
            button_apply.IsEnabled = false;
        }

        private void button_close_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
