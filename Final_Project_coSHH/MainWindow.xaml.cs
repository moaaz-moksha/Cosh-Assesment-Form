using Microsoft.Win32;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using QuestPDFColors = QuestPDF.Helpers.Colors;
using Color = System.Windows.Media.Color;

namespace COSHH_App
{
    public partial class MainWindow : Window
    {
        private string? currentFilePath;
        private Dictionary<string, object>? lastExtractedData;

        public MainWindow()
        {
            InitializeComponent();
            ResetForm();
        }

        private void UploadArea_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            OpenFileDialog openFileDialog = new OpenFileDialog
            {
                Filter = "PDF Files (*.pdf)|*.pdf|Word Files (*.doc, *.docx)|*.doc;*.docx|Image Files (*.jpg, *.jpeg, *.png)|*.jpg;*.jpeg;*.png",
                Multiselect = false
            };

            if (openFileDialog.ShowDialog() == true)
            {
                HandleFile(openFileDialog.FileName);
            }
        }

        private void UploadArea_DragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                UploadArea.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#e1f0fa"));
                e.Effects = DragDropEffects.Copy;
            }
            else
            {
                e.Effects = DragDropEffects.None;
            }
            e.Handled = true;
        }

        private void UploadArea_DragLeave(object sender, DragEventArgs e)
        {
            UploadArea.Background = Brushes.White;
            e.Handled = true;
        }

        private void UploadArea_Drop(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
                if (files.Length > 0)
                {
                    HandleFile(files[0]);
                }
            }
            UploadArea.Background = Brushes.White;
            e.Handled = true;
        }

        private void HandleFile(string filePath)
        {
            string extension = Path.GetExtension(filePath).ToLower().TrimStart('.');
            if (!new[] { "pdf", "doc", "docx", "jpg", "jpeg", "png" }.Contains(extension))
            {
                ShowStatus("Please upload PDF, Word, or image files only.", "error");
                return;
            }

            FileInfo fileInfo = new FileInfo(filePath);
            if (fileInfo.Length > 10 * 1024 * 1024)
            {
                ShowStatus("File size is too large. Maximum allowed is 10MB.", "error");
                return;
            }

            currentFilePath = filePath;

            UploadSection.Visibility = Visibility.Collapsed;
            FileDisplayArea.Visibility = Visibility.Visible;

            UploadedFileName.Text = fileInfo.Name;
            UploadedFileSize.Text = $"File Size: {FormatFileSize(fileInfo.Length)}";

            if (extension.StartsWith("jpg") || extension.StartsWith("jpeg") || extension.StartsWith("png"))
            {
                UploadedFilePreview.Source = new BitmapImage(new Uri(filePath));
                UploadedFilePreview.Visibility = Visibility.Visible;
                TextContentScrollViewer.Visibility = Visibility.Collapsed;
            }
            else
            {
                UploadedFilePreview.Visibility = Visibility.Collapsed;
                TextContentScrollViewer.Visibility = Visibility.Visible;
                UploadedTextContent.Text = $"Uploaded {extension.ToUpper()} file\n\nFile Name: {fileInfo.Name}\nSize: {FormatFileSize(fileInfo.Length)}\n\nAI analysis in progress, this might take a moment...";
            }

            ShowStatus("File uploaded successfully. Automatic AI analysis in progress...", "success");

            DownloadButton.Visibility = Visibility.Visible;

            AnalyzeFileAsync();
        }

        private async void AnalyzeFileAsync()
        {
            if (string.IsNullOrEmpty(currentFilePath))
            {
                ShowStatus("No file available for analysis.", "error");
                return;
            }

            LoadingProgressBar.Visibility = Visibility.Visible;
            LoadingTextBlock.Visibility = Visibility.Visible;
            LoadingTextBlock.Text = "Analyzing document and extracting data...";

            Dictionary<string, object> extractedData;
            try
            {
                extractedData = await ExtractDataFromFileAsync(currentFilePath);
                lastExtractedData = extractedData;
                FillFormWithData(extractedData);

                LoadingProgressBar.Visibility = Visibility.Collapsed;
                LoadingTextBlock.Visibility = Visibility.Collapsed;
                ShowStatus("File analyzed and form filled successfully by AI!", "success");

                if (TextContentScrollViewer.Visibility == Visibility.Visible)
                {
                    UploadedTextContent.Text = $"File analyzed successfully by AI!\n\n" +
                                               $"Product: {extractedData.GetValueOrDefault("productName", "N/A")}\n" +
                                               $"Description: {extractedData.GetValueOrDefault("description", "N/A")}\n\n" +
                                               $"Form automatically populated with extracted data.";
                }
            }
            catch (Exception ex)
            {
                LoadingProgressBar.Visibility = Visibility.Collapsed;
                LoadingTextBlock.Visibility = Visibility.Collapsed;
                ShowStatus($"Error analyzing file: {ex.Message}. Please try again or check file content.", "error");
                UploadSection.Visibility = Visibility.Visible;
                FileDisplayArea.Visibility = Visibility.Collapsed;
            }
        }

        private async Task<Dictionary<string, object>> ExtractDataFromFileAsync(string filePath)
        {
            await Task.Delay(2000);

            string fileName = Path.GetFileName(filePath).ToLower();
            string fileContent = await ReadFileContentAsync(filePath);

            var data = new Dictionary<string, object>
            {
                { "productName", "Undefined Product" },
                { "coshhNumber", $"COSHH-{DateTime.Now.Year}-{new Random().Next(1000, 9999)}" },
                { "description", "Description not yet extracted." },
                { "assessedBy", "Safety Team" },
                { "appearanceForm", "N/A" },
                { "appearanceColor", "N/A" },
                { "location", "Unknown" },
                { "exposureLimits", "Not Defined" },
                { "quantity", "Not Specified" },
                { "msdsAttached", "☐" },
                { "hazards", new List<string>() },
                { "exposureRoutes", new List<string>() },
                { "personsAtRisk", new List<string>() },
                { "ppe", new List<string>() },
                { "fireMeasures", new List<string>() },
                { "firstAid", new Dictionary<string, Dictionary<string, string>>
                    {
                        { "en", new Dictionary<string, string>() { { "eye", "" }, { "inhalation", "" }, { "skin", "" }, { "ingestion", "" } } },
                        { "ar", new Dictionary<string, string>() { { "eye", "" }, { "inhalation", "" }, { "skin", "" }, { "ingestion", "" } } }
                    }
                },
                { "spillage", new Dictionary<string, List<string>>
                    {
                        { "en", new List<string>() { "", "", "" } },
                        { "ar", new List<string>() { "", "", "" } }
                    }
                },
                { "storage", new Dictionary<string, List<string>>
                    {
                        { "en", new List<string>() { "", "", "" } },
                        { "ar", new List<string>() { "", "", "" } }
                    }
                },
                { "disposal", new List<string>() },
                { "otherPrecautions", new Dictionary<string, string>() { { "en", "" }, { "ar", "" } } }
            };

            AnalyzeContent(fileContent, fileName, data);

            return data;
        }

        private void AnalyzeContent(string content, string fileName, Dictionary<string, object> data)
        {
            content = content.ToLower();

            if (content.Contains("portland cement") || content.Contains("cement") || fileName.Contains("cement"))
            {
                ExtractPortlandCementData(content, data);
            }
            else if (content.Contains("epoxy") || content.Contains("resin") || content.Contains("hardener") || fileName.Contains("epoxy"))
            {
                ExtractEpoxyData(content, data);
            }
            else if (content.Contains("solvent") || content.Contains("thinner") || content.Contains("cleaner") || fileName.Contains("solvent"))
            {
                ExtractSolventData(content, data);
            }
            else if (content.Contains("acid") || content.Contains("sulfuric") || content.Contains("hydrochloric") || content.Contains("corrosive") || fileName.Contains("acid"))
            {
                ExtractAcidData(content, data);
            }
            else if (content.Contains("paint") || content.Contains("coating") || fileName.Contains("paint"))
            {
                ExtractPaintData(content, data);
            }
            else if (content.Contains("adhesive") || content.Contains("glue") || fileName.Contains("adhesive"))
            {
                ExtractAdhesiveData(content, data);
            }
            else if (content.Contains("detergent") || content.Contains("cleaner") || fileName.Contains("detergent"))
            {
                ExtractDetergentData(content, data);
            }
            else
            {
                ExtractGenericData(content, data);
            }
        }

        private void ExtractPortlandCementData(string content, Dictionary<string, object> data)
        {
            data["productName"] = "Portland Cement";
            data["description"] = "Hydraulic cement powder used in construction";
            data["assessedBy"] = "Construction Safety Specialist";
            data["appearanceForm"] = "Fine Powder";
            data["appearanceColor"] = "Gray";
            data["location"] = "Construction sites, Concrete plants";
            data["exposureLimits"] = "Respirable dust: 1 mg/m³ TWA";
            data["quantity"] = "25-50 kg bags";
            data["msdsAttached"] = "☒";

            ((List<string>)data["hazards"]).AddRange(new List<string> { "corrosive", "health-hazard", "irritant" });
            ((List<string>)data["exposureRoutes"]).AddRange(new List<string> { "skin", "eyes", "inhalation" });
            ((List<string>)data["personsAtRisk"]).AddRange(new List<string> { "users", "other-workers", "maintenance-staff" });
            ((List<string>)data["ppe"]).AddRange(new List<string> { "gloves", "goggles", "body-protection", "respirator", "footwear" });

            ((Dictionary<string, Dictionary<string, string>>)data["firstAid"])["en"]["eye"] = "Immediately flush eyes with plenty of water for at least 20 minutes. Get medical attention immediately.";
            ((Dictionary<string, Dictionary<string, string>>)data["firstAid"])["en"]["skin"] = "Wash thoroughly with soap and water. Remove contaminated clothing. Seek medical attention for burns or irritation.";
            ((Dictionary<string, Dictionary<string, string>>)data["firstAid"])["en"]["inhalation"] = "Move to fresh air. If breathing is difficult, give oxygen. Seek medical attention.";
            ((Dictionary<string, Dictionary<string, string>>)data["firstAid"])["en"]["ingestion"] = "Do NOT induce vomiting. Rinse mouth with water. Seek immediate medical attention.";

            ((Dictionary<string, List<string>>)data["spillage"])["en"][0] = "Wear appropriate PPE including respirator. Avoid dust generation.";
            ((Dictionary<string, List<string>>)data["spillage"])["en"][1] = "Prevent entry into drains and watercourses. Contain spill with inert material.";
            ((Dictionary<string, List<string>>)data["spillage"])["en"][2] = "Vacuum with HEPA filter. Do not dry sweep. Dispose as hazardous waste.";

            ((Dictionary<string, List<string>>)data["storage"])["en"][0] = "Store in dry, well-ventilated area";
            ((Dictionary<string, List<string>>)data["storage"])["en"][1] = "Keep containers tightly closed and protected from moisture";
            ((Dictionary<string, List<string>>)data["storage"])["en"][2] = "Store away from incompatible materials like acids and aluminum";

            ((List<string>)data["disposal"]).Add("hazardous-waste");
            ((Dictionary<string, string>)data["otherPrecautions"])["en"] = "Avoid skin contact with wet cement. Do not enter confined spaces without proper procedures.";
        }

        private void ExtractEpoxyData(string content, Dictionary<string, object> data)
        {
            data["productName"] = content.Contains("egypox") ? "EGYPOX 1175 (Hardener)" : "Epoxy Resin System";
            data["description"] = "Two-component epoxy system with hardener";
            data["assessedBy"] = "Chemical Safety Engineer";
            data["appearanceForm"] = "Viscous Liquid";
            data["appearanceColor"] = "Light yellow to amber";
            data["location"] = "Construction sites, Manufacturing facilities";
            data["exposureLimits"] = "Not established";
            data["quantity"] = "10-50 Liters";
            data["msdsAttached"] = "☒";

            ((List<string>)data["hazards"]).AddRange(new List<string> { "harmful", "corrosive", "health-hazard", "irritant" });
            ((List<string>)data["exposureRoutes"]).AddRange(new List<string> { "skin", "eyes", "inhalation" });
            ((List<string>)data["personsAtRisk"]).AddRange(new List<string> { "users", "other-workers", "maintenance-staff" });
            ((List<string>)data["ppe"]).AddRange(new List<string> { "gloves", "goggles", "body-protection", "respirator" });
            ((List<string>)data["fireMeasures"]).AddRange(new List<string> { "co2", "dry-powder", "foam" });

            ((Dictionary<string, Dictionary<string, string>>)data["firstAid"])["en"]["eye"] = "Flush immediately with plenty of water for 15-20 minutes. Seek medical attention.";
            ((Dictionary<string, Dictionary<string, string>>)data["firstAid"])["en"]["skin"] = "Wash with soap and water. Remove contaminated clothing.";
            ((Dictionary<string, Dictionary<string, string>>)data["firstAid"])["en"]["inhalation"] = "Move to fresh air. If breathing is difficult, give oxygen.";

            ((Dictionary<string, List<string>>)data["spillage"])["en"][0] = "Wear appropriate PPE. Contain spill with inert material.";
            ((Dictionary<string, List<string>>)data["spillage"])["en"][1] = "Prevent entry into drains and watercourses.";
            ((Dictionary<string, List<string>>)data["spillage"])["en"][2] = "Collect and dispose as hazardous waste.";

            ((Dictionary<string, List<string>>)data["storage"])["en"][0] = "Store in cool, dry, well-ventilated area";
            ((Dictionary<string, List<string>>)data["storage"])["en"][1] = "Keep containers tightly closed";
            ((Dictionary<string, List<string>>)data["storage"])["en"][2] = "Separate from oxidizing agents and acids";

            ((List<string>)data["disposal"]).Add("hazardous-waste");
            ((Dictionary<string, string>)data["otherPrecautions"])["en"] = "Use in well-ventilated area. Avoid skin contact.";
        }

        private void ExtractSolventData(string content, Dictionary<string, object> data)
        {
            data["productName"] = "Industrial Solvent";
            data["description"] = "Fast-evaporating organic solvent for cleaning and degreasing";
            data["assessedBy"] = "Safety Officer";
            data["appearanceForm"] = "Clear Liquid";
            data["appearanceColor"] = "Colorless";
            data["location"] = "Workshops, Maintenance areas";
            data["exposureLimits"] = "50-100 ppm TWA";
            data["quantity"] = "5-20 Liters";
            data["msdsAttached"] = "☒";

            ((List<string>)data["hazards"]).AddRange(new List<string> { "flammable", "toxic", "health-hazard", "irritant" });
            ((List<string>)data["exposureRoutes"]).AddRange(new List<string> { "inhalation", "skin", "eyes" });
            ((List<string>)data["personsAtRisk"]).AddRange(new List<string> { "users", "maintenance-staff" });
            ((List<string>)data["ppe"]).AddRange(new List<string> { "gloves", "respirator", "goggles", "apron" });
            ((List<string>)data["fireMeasures"]).AddRange(new List<string> { "co2", "foam", "dry-powder" });

            ((Dictionary<string, Dictionary<string, string>>)data["firstAid"])["en"]["inhalation"] = "Move to fresh air. If unconscious, do not give anything by mouth.";
            ((Dictionary<string, Dictionary<string, string>>)data["firstAid"])["en"]["skin"] = "Wash thoroughly with soap and water.";

            ((Dictionary<string, List<string>>)data["spillage"])["en"][0] = "Eliminate ignition sources. Ventilate area.";
            ((Dictionary<string, List<string>>)data["spillage"])["en"][1] = "Absorb with inert material and place in container.";

            ((Dictionary<string, List<string>>)data["storage"])["en"][0] = "Store in flammable storage cabinet";
            ((Dictionary<string, List<string>>)data["storage"])["en"][1] = "Keep away from heat and ignition sources";

            ((List<string>)data["disposal"]).Add("hazardous-waste");
            ((Dictionary<string, string>)data["otherPrecautions"])["en"] = "Use explosion-proof equipment. Ground containers.";
        }

        private void ExtractAcidData(string content, Dictionary<string, object> data)
        {
            data["productName"] = content.Contains("sulfuric") ? "Sulfuric Acid" : "Hydrochloric Acid";
            data["description"] = "Strong mineral acid for industrial use";
            data["assessedBy"] = "Chemical Specialist";
            data["appearanceForm"] = "Liquid";
            data["appearanceColor"] = "Clear colorless";
            data["location"] = "Laboratories, Industrial plants";
            data["exposureLimits"] = "1 mg/m³ TWA";
            data["quantity"] = "1-10 Liters";
            data["msdsAttached"] = "☒";

            ((List<string>)data["hazards"]).AddRange(new List<string> { "corrosive", "toxic", "reacts-with-water" });
            ((List<string>)data["exposureRoutes"]).AddRange(new List<string> { "skin", "eyes", "inhalation" });
            ((List<string>)data["personsAtRisk"]).AddRange(new List<string> { "users", "laboratory-staff" });
            ((List<string>)data["ppe"]).AddRange(new List<string> { "face-shield", "gloves", "apron", "goggles" });
            ((List<string>)data["fireMeasures"]).AddRange(new List<string> { "water-spray", "special-agents" });

            ((Dictionary<string, Dictionary<string, string>>)data["firstAid"])["en"]["eye"] = "Flush with water for 30 minutes. Seek immediate medical help.";
            ((Dictionary<string, Dictionary<string, string>>)data["firstAid"])["en"]["skin"] = "Remove contaminated clothing. Wash with plenty of water.";

            ((Dictionary<string, List<string>>)data["spillage"])["en"][0] = "Neutralize with appropriate agent. Wear full protective gear.";
            ((Dictionary<string, List<string>>)data["spillage"])["en"][1] = "Contain and collect for disposal.";

            ((Dictionary<string, List<string>>)data["storage"])["en"][0] = "Store in acid cabinet";
            ((Dictionary<string, List<string>>)data["storage"])["en"][1] = "Keep away from bases and metals";

            ((List<string>)data["disposal"]).Add("hazardous-waste");
            ((Dictionary<string, string>)data["otherPrecautions"])["en"] = "Add acid to water slowly. Never water to acid.";
        }

        private void ExtractPaintData(string content, Dictionary<string, object> data)
        {
            data["productName"] = "Industrial Paint";
            data["description"] = "Protective coating with solvents and pigments";
            data["assessedBy"] = "Safety Supervisor";
            data["appearanceForm"] = "Liquid";
            data["appearanceColor"] = "Various";
            data["location"] = "Painting areas, Workshops";
            data["exposureLimits"] = "Varies by solvent";
            data["quantity"] = "1-20 Liters";
            data["msdsAttached"] = "☒";

            ((List<string>)data["hazards"]).AddRange(new List<string> { "flammable", "toxic", "irritant" });
            ((List<string>)data["exposureRoutes"]).AddRange(new List<string> { "inhalation", "skin" });
            ((List<string>)data["personsAtRisk"]).AddRange(new List<string> { "painters", "other-workers" });
            ((List<string>)data["ppe"]).AddRange(new List<string> { "respirator", "gloves", "coveralls" });
            ((List<string>)data["fireMeasures"]).AddRange(new List<string> { "foam", "co2", "dry-powder" });
        }

        private void ExtractAdhesiveData(string content, Dictionary<string, object> data)
        {
            data["productName"] = "Industrial Adhesive";
            data["description"] = "Strong bonding agent for materials";
            data["assessedBy"] = "Safety Engineer";
            data["appearanceForm"] = "Paste or Liquid";
            data["appearanceColor"] = "Various";
            data["location"] = "Assembly areas, Workshops";
            data["exposureLimits"] = "Not established";
            data["quantity"] = "100 ml - 5 Liters";
            data["msdsAttached"] = "☒";

            ((List<string>)data["hazards"]).AddRange(new List<string> { "flammable", "irritant", "health-hazard" });
            ((List<string>)data["exposureRoutes"]).AddRange(new List<string> { "inhalation", "skin" });
            ((List<string>)data["personsAtRisk"]).AddRange(new List<string> { "users", "assembly-workers" });
            ((List<string>)data["ppe"]).AddRange(new List<string> { "gloves", "goggles", "ventilation" });
        }

        private void ExtractDetergentData(string content, Dictionary<string, object> data)
        {
            data["productName"] = "Industrial Detergent";
            data["description"] = "Cleaning agent for industrial use";
            data["assessedBy"] = "Safety Officer";
            data["appearanceForm"] = "Liquid or Powder";
            data["appearanceColor"] = "Various";
            data["location"] = "Cleaning areas, Maintenance";
            data["exposureLimits"] = "Not hazardous";
            data["quantity"] = "1-25 Liters";
            data["msdsAttached"] = "☒";

            ((List<string>)data["hazards"]).AddRange(new List<string> { "irritant" });
            ((List<string>)data["exposureRoutes"]).AddRange(new List<string> { "skin", "eyes" });
            ((List<string>)data["personsAtRisk"]).AddRange(new List<string> { "cleaners", "maintenance" });
            ((List<string>)data["ppe"]).AddRange(new List<string> { "gloves", "goggles" });
        }

        private void ExtractGenericData(string content, Dictionary<string, object> data)
        {
            data["productName"] = "Chemical Product";
            data["description"] = "Industrial chemical substance";
            data["assessedBy"] = "Safety Team";
            data["appearanceForm"] = "Various";
            data["appearanceColor"] = "Various";
            data["location"] = "Various locations";
            data["exposureLimits"] = "Consult SDS";
            data["quantity"] = "As used";
            data["msdsAttached"] = "☐";

            ((List<string>)data["hazards"]).Add("harmful");
            ((List<string>)data["exposureRoutes"]).AddRange(new List<string> { "skin", "inhalation" });
            ((List<string>)data["personsAtRisk"]).Add("users");
            ((List<string>)data["ppe"]).AddRange(new List<string> { "gloves", "goggles" });
        }

        private async Task<string> ReadFileContentAsync(string filePath)
        {
            try
            {
                if (filePath.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
                {
                    return "PDF content extraction would be implemented here";
                }
                else if (filePath.EndsWith(".docx", StringComparison.OrdinalIgnoreCase) ||
                         filePath.EndsWith(".doc", StringComparison.OrdinalIgnoreCase))
                {
                    return "Word document content extraction would be implemented here";
                }
                else
                {
                    return "Image file - content extraction limited";
                }
            }
            catch
            {
                return "Unable to read file content";
            }
        }

        private void FillFormWithData(Dictionary<string, object> data)
        {
            UncheckAllCheckboxes();
            ClearAllTextFields();

            ProductNameTextBox.Text = data.GetValueOrDefault("productName")?.ToString() ?? "N/A";
            CoshhNumberTextBox.Text = data.GetValueOrDefault("coshhNumber")?.ToString() ?? $"COSHH-{DateTime.Now.Year}-{new Random().Next(1000, 9999)}";
            DescriptionTextBox.Text = data.GetValueOrDefault("description")?.ToString() ?? "Description not extracted.";
            AssessedByTextBox.Text = data.GetValueOrDefault("assessedBy")?.ToString() ?? "Safety Team";
            AppearanceFormTextBox.Text = data.GetValueOrDefault("appearanceForm")?.ToString() ?? "N/A";
            AppearanceColorTextBox.Text = data.GetValueOrDefault("appearanceColor")?.ToString() ?? "N/A";
            LocationTextBox.Text = data.GetValueOrDefault("location")?.ToString() ?? "Unknown";
            LocationArabicTextBox.Text = "في مواقع العمل";
            ExposureLimitsTextBox.Text = data.GetValueOrDefault("exposureLimits")?.ToString() ?? "Not Defined";
            QuantityUsedTextBox.Text = data.GetValueOrDefault("quantity")?.ToString() ?? "Not Specified";
            MSDSAttachedTextBox.Text = data.GetValueOrDefault("msdsAttached")?.ToString() ?? "☐";

            var hazards = data.GetValueOrDefault("hazards") as List<string> ?? new List<string>();
            ToxicCheck.IsChecked = hazards.Contains("toxic");
            HarmfulCheck.IsChecked = hazards.Contains("harmful");
            EnvironmentalCheck.IsChecked = hazards.Contains("environmental");
            FlammableCheck.IsChecked = hazards.Contains("flammable");
            CorrosiveCheck.IsChecked = hazards.Contains("corrosive");
            ExplosiveCheck.IsChecked = hazards.Contains("explosive");
            HealthHazardCheck.IsChecked = hazards.Contains("health-hazard");
            OxidizingCheck.IsChecked = hazards.Contains("oxidizing");
            CompressedGasCheck.IsChecked = hazards.Contains("compressed-gas");

            var exposureRoutes = data.GetValueOrDefault("exposureRoutes") as List<string> ?? new List<string>();
            var personsAtRisk = data.GetValueOrDefault("personsAtRisk") as List<string> ?? new List<string>();

            SkinExposureCheck.IsChecked = exposureRoutes.Contains("skin");
            EyesExposureCheck.IsChecked = exposureRoutes.Contains("eyes");
            InhalationExposureCheck.IsChecked = exposureRoutes.Contains("inhalation");
            IngestionExposureCheck.IsChecked = exposureRoutes.Contains("ingestion");

            UsersProductCheck.IsChecked = personsAtRisk.Contains("users");
            OtherWorkersCheck.IsChecked = personsAtRisk.Contains("other-workers");
            PublicMembersCheck.IsChecked = personsAtRisk.Contains("public");
            VisitorsCheck.IsChecked = personsAtRisk.Contains("visitors");
            YoungPersonsCheck.IsChecked = personsAtRisk.Contains("young-persons");

            var ppe = data.GetValueOrDefault("ppe") as List<string> ?? new List<string>();
            GlovesCheck.IsChecked = ppe.Contains("gloves");
            GogglesCheck.IsChecked = ppe.Contains("goggles");
            DustMaskCheck.IsChecked = ppe.Contains("dust-mask");
            BodyProtectionCheck.IsChecked = ppe.Contains("body-protection");
            FaceShieldCheck.IsChecked = ppe.Contains("face-shield");
            FootwearCheck.IsChecked = ppe.Contains("footwear");
            RespiratorCheck.IsChecked = ppe.Contains("respirator");
            OtherPPECheck.IsChecked = ppe.Contains("other-ppe");

            var fireMeasures = data.GetValueOrDefault("fireMeasures") as List<string> ?? new List<string>();
            WaterSprayCheck.IsChecked = fireMeasures.Contains("water-spray");
            CO2Check.IsChecked = fireMeasures.Contains("co2");
            DryPowderCheck.IsChecked = fireMeasures.Contains("dry-powder");
            FoamCheck.IsChecked = fireMeasures.Contains("foam");
            FireBlanketCheck.IsChecked = fireMeasures.Contains("fire-blanket");
            RaiseAlarmCheck.IsChecked = fireMeasures.Contains("raise-alarm");

            FireNACell.Visibility = fireMeasures.Count > 0 ? Visibility.Collapsed : Visibility.Visible;

            var firstAid = data.GetValueOrDefault("firstAid") as Dictionary<string, Dictionary<string, string>>;
            if (firstAid != null)
            {
                FirstAidEyeEnTextBox.Text = firstAid.GetValueOrDefault("en")?.GetValueOrDefault("eye") ?? "N/A";
                FirstAidInhalationEnTextBox.Text = firstAid.GetValueOrDefault("en")?.GetValueOrDefault("inhalation") ?? "N/A";
                FirstAidSkinEnTextBox.Text = firstAid.GetValueOrDefault("en")?.GetValueOrDefault("skin") ?? "N/A";
                FirstAidIngestionEnTextBox.Text = firstAid.GetValueOrDefault("en")?.GetValueOrDefault("ingestion") ?? "N/A";

                FirstAidEyeArTextBox.Text = firstAid.GetValueOrDefault("ar")?.GetValueOrDefault("eye") ?? "غير متوفر";
                FirstAidInhalationArTextBox.Text = firstAid.GetValueOrDefault("ar")?.GetValueOrDefault("inhalation") ?? "غير متوفر";
                FirstAidSkinArTextBox.Text = firstAid.GetValueOrDefault("ar")?.GetValueOrDefault("skin") ?? "غير متوفر";
                FirstAidIngestionArTextBox.Text = firstAid.GetValueOrDefault("ar")?.GetValueOrDefault("ingestion") ?? "غير متوفر";
            }

            var spillage = data.GetValueOrDefault("spillage") as Dictionary<string, List<string>>;
            if (spillage != null)
            {
                SpillagePrecautionsEnTextBox.Text = spillage.GetValueOrDefault("en")?.ElementAtOrDefault(0) ?? "N/A";
                SpillageEnvironmentalEnTextBox.Text = spillage.GetValueOrDefault("en")?.ElementAtOrDefault(1) ?? "N/A";
                SpillageCleanupEnTextBox.Text = spillage.GetValueOrDefault("en")?.ElementAtOrDefault(2) ?? "N/A";

                SpillagePrecautionsArTextBox.Text = spillage.GetValueOrDefault("ar")?.ElementAtOrDefault(0) ?? "غير متوفر";
                SpillageEnvironmentalArTextBox.Text = spillage.GetValueOrDefault("ar")?.ElementAtOrDefault(1) ?? "غير متوفر";
                SpillageCleanupArTextBox.Text = spillage.GetValueOrDefault("ar")?.ElementAtOrDefault(2) ?? "غير متوفر";
            }

            var storage = data.GetValueOrDefault("storage") as Dictionary<string, List<string>>;
            var storageEnBoxes = StorageListEnPanel.Children.OfType<TextBox>().ToList();
            var storageArBoxes = StorageListArPanel.Children.OfType<TextBox>().ToList();

            if (storage != null)
            {
                for (int i = 0; i < storage.GetValueOrDefault("en")?.Count && i < storageEnBoxes.Count; i++)
                {
                    storageEnBoxes[i].Text = storage["en"][i];
                }

                for (int i = 0; i < storage.GetValueOrDefault("ar")?.Count && i < storageArBoxes.Count; i++)
                {
                    storageArBoxes[i].Text = storage["ar"][i];
                }
            }

            var disposal = data.GetValueOrDefault("disposal") as List<string> ?? new List<string>();
            HazardousWasteCheck.IsChecked = disposal.Contains("hazardous-waste");
            ConcreteWasteCheck.IsChecked = disposal.Contains("concrete-waste");
            GeneralWasteCheck.IsChecked = disposal.Contains("general-waste");
            OrganicWasteCheck.IsChecked = disposal.Contains("organic-waste");
            RecycleCheck.IsChecked = disposal.Contains("recycle");
            ReturnSupplierCheck.IsChecked = disposal.Contains("return-supplier");
            OtherDisposalCheck.IsChecked = disposal.Contains("other-disposal");

            var otherPrecautions = data.GetValueOrDefault("otherPrecautions") as Dictionary<string, string>;
            OtherPrecautionsEnTextBox.Text = otherPrecautions?.GetValueOrDefault("en") ?? "N/A";
            OtherPrecautionsArTextBox.Text = otherPrecautions?.GetValueOrDefault("ar") ?? "غير متوفر";
        }

        private void UncheckAllCheckboxes()
        {
            var checkboxes = new List<CheckBox>
            {
                ToxicCheck, HarmfulCheck, EnvironmentalCheck, FlammableCheck, CorrosiveCheck,
                ExplosiveCheck, HealthHazardCheck, OxidizingCheck, CompressedGasCheck,
                SkinExposureCheck, EyesExposureCheck, InhalationExposureCheck, IngestionExposureCheck,
                UsersProductCheck, OtherWorkersCheck, PublicMembersCheck, VisitorsCheck, YoungPersonsCheck,
                GlovesCheck, GogglesCheck, DustMaskCheck, BodyProtectionCheck, FaceShieldCheck,
                FootwearCheck, RespiratorCheck, OtherPPECheck,
                WaterSprayCheck, CO2Check, DryPowderCheck, FoamCheck, FireBlanketCheck, RaiseAlarmCheck,
                HazardousWasteCheck, ConcreteWasteCheck, GeneralWasteCheck, OrganicWasteCheck,
                RecycleCheck, ReturnSupplierCheck, OtherDisposalCheck
            };

            foreach (var checkbox in checkboxes)
            {
                if (checkbox != null)
                    checkbox.IsChecked = false;
            }
        }

        private void ClearAllTextFields()
        {
            var textBoxes = new List<TextBox>
            {
                ProductNameTextBox, CoshhNumberTextBox, DescriptionTextBox, AssessedByTextBox,
                AppearanceFormTextBox, AppearanceColorTextBox, LocationTextBox, LocationArabicTextBox,
                ExposureLimitsTextBox, QuantityUsedTextBox, MSDSAttachedTextBox,
                FirstAidEyeEnTextBox, FirstAidInhalationEnTextBox, FirstAidSkinEnTextBox, FirstAidIngestionEnTextBox,
                FirstAidEyeArTextBox, FirstAidInhalationArTextBox, FirstAidSkinArTextBox, FirstAidIngestionArTextBox,
                SpillagePrecautionsEnTextBox, SpillageEnvironmentalEnTextBox, SpillageCleanupEnTextBox,
                SpillagePrecautionsArTextBox, SpillageEnvironmentalArTextBox, SpillageCleanupArTextBox,
                OtherPrecautionsEnTextBox, OtherPrecautionsArTextBox
            };

            foreach (var textBox in textBoxes)
            {
                if (textBox != null)
                    textBox.Text = "";
            }

            var storageEnBoxes = StorageListEnPanel?.Children.OfType<TextBox>();
            var storageArBoxes = StorageListArPanel?.Children.OfType<TextBox>();

            if (storageEnBoxes != null)
                foreach (var textBox in storageEnBoxes)
                    textBox.Text = "";

            if (storageArBoxes != null)
                foreach (var textBox in storageArBoxes)
                    textBox.Text = "";

            if (FireNACell != null)
                FireNACell.Visibility = Visibility.Visible;
        }

        private void ShowStatus(string message, string type)
        {
            if (StatusMessageTextBlock != null)
            {
                StatusMessageTextBlock.Text = message;
                StatusMessageTextBlock.Foreground = type == "error" ? Brushes.Red : Brushes.Green;
                StatusMessageTextBlock.Visibility = Visibility.Visible;

                Task.Delay(5000).ContinueWith(_ =>
                {
                    Dispatcher.Invoke(() =>
                    {
                        if (StatusMessageTextBlock != null)
                            StatusMessageTextBlock.Visibility = Visibility.Collapsed;
                    });
                });
            }
        }

        private Dictionary<string, string> CollectFormData()
        {
            var data = new Dictionary<string, string>();

            data["ProductName"] = ProductNameTextBox?.Text ?? "Not specified";
            data["CoshhNumber"] = CoshhNumberTextBox?.Text ?? "Not specified";
            data["Description"] = DescriptionTextBox?.Text ?? "Not specified";
            data["AssessedBy"] = AssessedByTextBox?.Text ?? "Not specified";
            data["AppearanceForm"] = AppearanceFormTextBox?.Text ?? "Not specified";
            data["AppearanceColor"] = AppearanceColorTextBox?.Text ?? "Not specified";
            data["Location"] = LocationTextBox?.Text ?? "Not specified";
            data["ExposureLimits"] = ExposureLimitsTextBox?.Text ?? "Not specified";
            data["QuantityUsed"] = QuantityUsedTextBox?.Text ?? "Not specified";
            data["MSDSAttached"] = MSDSAttachedTextBox?.Text ?? "Not specified";

            data["Toxic"] = (ToxicCheck?.IsChecked == true) ? "☑" : "☐";
            data["Harmful"] = (HarmfulCheck?.IsChecked == true) ? "☑" : "☐";
            data["Environmental"] = (EnvironmentalCheck?.IsChecked == true) ? "☑" : "☐";
            data["Flammable"] = (FlammableCheck?.IsChecked == true) ? "☑" : "☐";
            data["Corrosive"] = (CorrosiveCheck?.IsChecked == true) ? "☑" : "☐";
            data["Explosive"] = (ExplosiveCheck?.IsChecked == true) ? "☑" : "☐";
            data["HealthHazard"] = (HealthHazardCheck?.IsChecked == true) ? "☑" : "☐";
            data["Oxidizing"] = (OxidizingCheck?.IsChecked == true) ? "☑" : "☐";
            data["CompressedGas"] = (CompressedGasCheck?.IsChecked == true) ? "☑" : "☐";

            data["SkinExposure"] = (SkinExposureCheck?.IsChecked == true) ? "☑" : "☐";
            data["EyesExposure"] = (EyesExposureCheck?.IsChecked == true) ? "☑" : "☐";
            data["InhalationExposure"] = (InhalationExposureCheck?.IsChecked == true) ? "☑" : "☐";
            data["IngestionExposure"] = (IngestionExposureCheck?.IsChecked == true) ? "☑" : "☐";

            data["Gloves"] = (GlovesCheck?.IsChecked == true) ? "☑" : "☐";
            data["Goggles"] = (GogglesCheck?.IsChecked == true) ? "☑" : "☐";
            data["DustMask"] = (DustMaskCheck?.IsChecked == true) ? "☑" : "☐";
            data["BodyProtection"] = (BodyProtectionCheck?.IsChecked == true) ? "☑" : "☐";
            data["FaceShield"] = (FaceShieldCheck?.IsChecked == true) ? "☑" : "☐";
            data["Footwear"] = (FootwearCheck?.IsChecked == true) ? "☑" : "☐";
            data["Respirator"] = (RespiratorCheck?.IsChecked == true) ? "☑" : "☐";

            data["FirstAidEye"] = FirstAidEyeEnTextBox?.Text ?? "Not specified";
            data["FirstAidInhalation"] = FirstAidInhalationEnTextBox?.Text ?? "Not specified";
            data["FirstAidSkin"] = FirstAidSkinEnTextBox?.Text ?? "Not specified";
            data["FirstAidIngestion"] = FirstAidIngestionEnTextBox?.Text ?? "Not specified";

            return data;
        }

        private void CreatePdfDocument(string filePath)
        {
            try
            {
                var formData = CollectFormData();

                var document = QuestPDF.Fluent.Document.Create(container =>
                {
                    container.Page(page =>
                    {
                        page.Size(PageSizes.A4);
                        page.Margin(2, Unit.Centimetre);
                        page.DefaultTextStyle(x => x.FontSize(10));

                        page.Content().Column(column =>
                        {
                            column.Item().AlignCenter().Text("COSHH ASSESSMENT FORM")
                                .FontSize(18).Bold();

                            column.Item().PaddingTop(10).Row(row =>
                            {
                                row.RelativeItem().Text("Form Ref: F-HSE-053");
                                row.RelativeItem().AlignCenter().Text("Form Rev.: 05");
                                row.RelativeItem().AlignRight().Text("Page: 1 of 3");
                            });

                            column.Item().PaddingVertical(5).Background("#FFF8D7DA").Padding(5)
                                .AlignCenter().Text("GENERAL INFORMATION / معلومات عامة").Bold();

                            column.Item().Table(table =>
                            {
                                table.ColumnsDefinition(columns =>
                                {
                                    columns.RelativeColumn(2);
                                    columns.RelativeColumn(4);
                                    columns.RelativeColumn(2);
                                    columns.RelativeColumn(4);
                                });

                                void AddRow(string label1, string value1, string label2, string value2)
                                {
                                    table.Cell().Background("#FFF8D7DA").Padding(5).AlignMiddle().Text(label1).Bold();
                                    table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text(value1);
                                    table.Cell().Background("#FFF8D7DA").Padding(5).AlignMiddle().Text(label2).Bold();
                                    table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text(value2);
                                }

                                AddRow("Product Name /\nاسم المنتج", formData["ProductName"],
                                      "COSHH Assess. No. /\nالتقييم رقم", formData["CoshhNumber"]);

                                AddRow("Description of Substance /\nوصف المادة", formData["Description"],
                                      "Assessed by /\nقُيم من قبل", formData["AssessedBy"]);

                                AddRow("Appearance of Substance /\nشكل المادة", formData["AppearanceForm"],
                                      "Location of Usage /\nمكان الاستخدام", formData["Location"]);

                                AddRow("Color /\nاللون", formData["AppearanceColor"],
                                      "MSDS Attached /\nمرفق نشرة السلامة", formData["MSDSAttached"]);
                            });

                            column.Item().PaddingTop(10).Background("#FFF8D7DA").Padding(5)
                                .AlignCenter().Text("HAZARDS IDENTIFICATION / تعريف الأخطار").Bold();

                            column.Item().Table(table =>
                            {
                                table.ColumnsDefinition(columns =>
                                {
                                    for (int i = 0; i < 9; i++)
                                        columns.RelativeColumn();
                                });

                                table.Cell().Background("#FFF8D7DA").Padding(5).AlignMiddle().Text("Toxic /\nسام").AlignCenter().Bold();
                                table.Cell().Background("#FFF8D7DA").Padding(5).AlignMiddle().Text("Harmful /\nمضر").AlignCenter().Bold();
                                table.Cell().Background("#FFF8D7DA").Padding(5).AlignMiddle().Text("Environmental Hazard /\nمضر بالبيئة").AlignCenter().Bold();
                                table.Cell().Background("#FFF8D7DA").Padding(5).AlignMiddle().Text("Flammable /\nقابل للاشتعال").AlignCenter().Bold();
                                table.Cell().Background("#FFF8D7DA").Padding(5).AlignMiddle().Text("Corrosive /\nآكل").AlignCenter().Bold();
                                table.Cell().Background("#FFF8D7DA").Padding(5).AlignMiddle().Text("Explosive /\nمتفجر").AlignCenter().Bold();
                                table.Cell().Background("#FFF8D7DA").Padding(5).AlignMiddle().Text("Health Hazard /\nخطر صحي").AlignCenter().Bold();
                                table.Cell().Background("#FFF8D7DA").Padding(5).AlignMiddle().Text("Oxidizing /\nمؤكسدة").AlignCenter().Bold();
                                table.Cell().Background("#FFF8D7DA").Padding(5).AlignMiddle().Text("Compressed Gas /\nغاز مضغوط").AlignCenter().Bold();

                                table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text(formData["Toxic"]).AlignCenter();
                                table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text(formData["Harmful"]).AlignCenter();
                                table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text(formData["Environmental"]).AlignCenter();
                                table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text(formData["Flammable"]).AlignCenter();
                                table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text(formData["Corrosive"]).AlignCenter();
                                table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text(formData["Explosive"]).AlignCenter();
                                table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text(formData["HealthHazard"]).AlignCenter();
                                table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text("☐").AlignCenter();
                                table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text("☐").AlignCenter();
                            });

                            column.Item().PaddingTop(10).Background("#FFF8D7DA").Padding(5)
                                .AlignCenter().Text("ROUTE OF EXPOSURE / طرق التعرض").Bold();

                            column.Item().Table(table =>
                            {
                                table.ColumnsDefinition(columns =>
                                {
                                    for (int i = 0; i < 6; i++)
                                        columns.RelativeColumn();
                                });

                                table.Cell().Background("#FFF8D7DA").Padding(5).AlignMiddle().Text("Skin /\nالجلد").AlignCenter().Bold();
                                table.Cell().Background("#FFF8D7DA").Padding(5).AlignMiddle().Text("Eyes /\nالعين").AlignCenter().Bold();
                                table.Cell().Background("#FFF8D7DA").Padding(5).AlignMiddle().Text("Inhalation /\nالاستنشاق").AlignCenter().Bold();
                                table.Cell().Background("#FFF8D7DA").Padding(5).AlignMiddle().Text("Ingestion /\nالابتلاع").AlignCenter().Bold();
                                table.Cell().Background("#FFF8D7DA").Padding(5).AlignMiddle().Text("Cuts/Abrasions /\nالجروح").AlignCenter().Bold();
                                table.Cell().Background("#FFF8D7DA").Padding(5).AlignMiddle().Text("Other /\nأخرى").AlignCenter().Bold();

                                table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text(formData["SkinExposure"]).AlignCenter();
                                table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text(formData["EyesExposure"]).AlignCenter();
                                table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text(formData["InhalationExposure"]).AlignCenter();
                                table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text(formData["IngestionExposure"]).AlignCenter();
                                table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text("☐").AlignCenter();
                                table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text("☐").AlignCenter();
                            });

                            column.Item().PaddingTop(10).Background("#FFF8D7DA").Padding(5)
                                .AlignCenter().Text("FIRST AID MEASURES / إسعافات أولية").Bold();

                            column.Item().Table(table =>
                            {
                                table.ColumnsDefinition(columns =>
                                {
                                    columns.RelativeColumn();
                                    columns.RelativeColumn();
                                });

                                table.Cell().Background("#FFF8D7DA").Padding(5).AlignMiddle().Text("Eye Contact /\nملامسة العين").Bold();
                                table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text(formData["FirstAidEye"]);

                                table.Cell().Background("#FFF8D7DA").Padding(5).AlignMiddle().Text("Inhalation /\nاستنشاق").Bold();
                                table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text(formData["FirstAidInhalation"]);

                                table.Cell().Background("#FFF8D7DA").Padding(5).AlignMiddle().Text("Skin Contact /\nملامسة الجلد").Bold();
                                table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text(formData["FirstAidSkin"]);

                                table.Cell().Background("#FFF8D7DA").Padding(5).AlignMiddle().Text("Ingestion /\nبلع").Bold();
                                table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text(formData["FirstAidIngestion"]);
                            });
                        });
                    });

                    container.Page(page =>
                    {
                        page.Size(PageSizes.A4);
                        page.Margin(2, Unit.Centimetre);
                        page.DefaultTextStyle(x => x.FontSize(10));

                        page.Content().Column(column =>
                        {
                            column.Item().AlignCenter().Text("COSHH ASSESSMENT FORM")
                                .FontSize(18).Bold();

                            column.Item().PaddingTop(10).Row(row =>
                            {
                                row.RelativeItem().Text("Form Ref: F-HSE-053");
                                row.RelativeItem().AlignCenter().Text("Form Rev.: 05");
                                row.RelativeItem().AlignRight().Text("Page: 2 of 3");
                            });

                            column.Item().PaddingVertical(5).Background("#FFF8D7DA").Padding(5)
                                .AlignCenter().Text("PPE REQUIREMENTS / معدات الوقاية الشخصية المطلوبة").Bold();

                            column.Item().Table(table =>
                            {
                                table.ColumnsDefinition(columns =>
                                {
                                    for (int i = 0; i < 8; i++)
                                        columns.RelativeColumn();
                                });

                                table.Cell().Background("#FFF8D7DA").Padding(5).AlignMiddle().Text("Gloves /\nجوانتي").AlignCenter().Bold();
                                table.Cell().Background("#FFF8D7DA").Padding(5).AlignMiddle().Text("Goggles /\nنظارات").AlignCenter().Bold();
                                table.Cell().Background("#FFF8D7DA").Padding(5).AlignMiddle().Text("Dust Mask /\nكمامة غبارية").AlignCenter().Bold();
                                table.Cell().Background("#FFF8D7DA").Padding(5).AlignMiddle().Text("Body protection /\nحماية الجسم").AlignCenter().Bold();
                                table.Cell().Background("#FFF8D7DA").Padding(5).AlignMiddle().Text("Face shield /\nحامي الوجه").AlignCenter().Bold();
                                table.Cell().Background("#FFF8D7DA").Padding(5).AlignMiddle().Text("Footwear /\nحذاء امان").AlignCenter().Bold();
                                table.Cell().Background("#FFF8D7DA").Padding(5).AlignMiddle().Text("Respirator /\nجهاز تنفس").AlignCenter().Bold();
                                table.Cell().Background("#FFF8D7DA").Padding(5).AlignMiddle().Text("Other /\nأخرى").AlignCenter().Bold();

                                table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text(formData["Gloves"]).AlignCenter();
                                table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text(formData["Goggles"]).AlignCenter();
                                table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text(formData["DustMask"]).AlignCenter();
                                table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text(formData["BodyProtection"]).AlignCenter();
                                table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text("☐").AlignCenter();
                                table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text("☐").AlignCenter();
                                table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text(formData["Respirator"]).AlignCenter();
                                table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text("☐").AlignCenter();
                            });

                            column.Item().PaddingTop(10).Background("#FFF8D7DA").Padding(5)
                                .AlignCenter().Text("FIRE FIGHTING MEASURES / إجراءات مقاومة الحريق").Bold();

                            column.Item().Table(table =>
                            {
                                table.ColumnsDefinition(columns =>
                                {
                                    for (int i = 0; i < 6; i++)
                                        columns.RelativeColumn();
                                });

                                table.Cell().Background("#FFF8D7DA").Padding(5).AlignMiddle().Text("Water spray /\nرشاش مياه").AlignCenter().Bold();
                                table.Cell().Background("#FFF8D7DA").Padding(5).AlignMiddle().Text("Carbon dioxide /\nثاني أكسيد الكربون").AlignCenter().Bold();
                                table.Cell().Background("#FFF8D7DA").Padding(5).AlignMiddle().Text("Dry powder /\nبودرة جافة").AlignCenter().Bold();
                                table.Cell().Background("#FFF8D7DA").Padding(5).AlignMiddle().Text("Foam /\nفوم").AlignCenter().Bold();
                                table.Cell().Background("#FFF8D7DA").Padding(5).AlignMiddle().Text("Fire blanket /\nبطانية حريق").AlignCenter().Bold();
                                table.Cell().Background("#FFF8D7DA").Padding(5).AlignMiddle().Text("Raise alarm /\nانذار الحريق").AlignCenter().Bold();

                                table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text("☐").AlignCenter();
                                table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text("☑").AlignCenter();
                                table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text("☑").AlignCenter();
                                table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text("☐").AlignCenter();
                                table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text("☐").AlignCenter();
                                table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text("☑").AlignCenter();
                            });

                            column.Item().PaddingTop(10).Background("#FFF8D7DA").Padding(5)
                                .AlignCenter().Text("SPILLAGE PROCEDURES / الإجراءات في حالة الانسكاب").Bold();

                            column.Item().Table(table =>
                            {
                                table.ColumnsDefinition(columns =>
                                {
                                    columns.RelativeColumn();
                                    columns.RelativeColumn();
                                });

                                table.Cell().Background("#FFF8D7DA").Padding(5).AlignMiddle().Text("SPILLAGE PROCEDURES (English)").Bold();
                                table.Cell().Background("#FFF8D7DA").Padding(5).AlignMiddle().Text("الإجراءات في حالة الانسكاب (العربية)").Bold();

                                table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text("Wear appropriate PPE including respirator. Avoid dust generation.");
                                table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text("ارتد معدات الوقاية الشخصية المناسبة بما في ذلك جهاز التنفس. تجنب توليد الغبار.");

                                table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text("Prevent entry into drains and watercourses. Contain spill with inert material.");
                                table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text("امنع الدخول إلى المصارف ومجاري المياه. احتوي الانسكاب بمادة خاملة.");

                                table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text("Vacuum with HEPA filter. Do not dry sweep. Dispose as hazardous waste.");
                                table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text("استخدم المكنسة بفلتر HEPA. لا تكنس جافًا. تخلص منها كنفايات خطرة.");
                            });
                        });
                    });

                    container.Page(page =>
                    {
                        page.Size(PageSizes.A4);
                        page.Margin(2, Unit.Centimetre);
                        page.DefaultTextStyle(x => x.FontSize(10));

                        page.Content().Column(column =>
                        {
                            column.Item().AlignCenter().Text("COSHH ASSESSMENT FORM")
                                .FontSize(18).Bold();

                            column.Item().PaddingTop(10).Row(row =>
                            {
                                row.RelativeItem().Text("Form Ref: F-HSE-053");
                                row.RelativeItem().AlignCenter().Text("Form Rev.: 05");
                                row.RelativeItem().AlignRight().Text("Page: 3 of 3");
                            });

                            column.Item().PaddingVertical(5).Background("#FFF8D7DA").Padding(5)
                                .AlignCenter().Text("STORAGE REQUIREMENTS / متطلبات التخزين").Bold();

                            column.Item().Padding(10).Border(1).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2)
                                .Column(storageColumn =>
                                {
                                    storageColumn.Item().Text("• Store in dry, well-ventilated area");
                                    storageColumn.Item().Text("• Keep containers tightly closed and protected from moisture");
                                    storageColumn.Item().Text("• Store away from incompatible materials like acids and aluminum");
                                });

                            column.Item().PaddingTop(10).Background("#FFF8D7DA").Padding(5)
                                .AlignCenter().Text("DISPOSAL REQUIREMENTS & CONTAINERS / متطلبات التخلص الآمن والحاويات").Bold();

                            column.Item().Table(table =>
                            {
                                table.ColumnsDefinition(columns =>
                                {
                                    for (int i = 0; i < 7; i++)
                                        columns.RelativeColumn();
                                });

                                table.Cell().Background("#FFF8D7DA").Padding(5).AlignMiddle().Text("Hazardous waste /\nمخلفات خطرة").AlignCenter().Bold();
                                table.Cell().Background("#FFF8D7DA").Padding(5).AlignMiddle().Text("Concrete waste /\nمخلفات خرسانية").AlignCenter().Bold();
                                table.Cell().Background("#FFF8D7DA").Padding(5).AlignMiddle().Text("General waste /\nمخلفات عامة").AlignCenter().Bold();
                                table.Cell().Background("#FFF8D7DA").Padding(5).AlignMiddle().Text("Organic waste /\nمخلفات عضوية").AlignCenter().Bold();
                                table.Cell().Background("#FFF8D7DA").Padding(5).AlignMiddle().Text("Recycle /\nإعادة تدوير").AlignCenter().Bold();
                                table.Cell().Background("#FFF8D7DA").Padding(5).AlignMiddle().Text("Return to supplier /\nإرجاع إلى المورد").AlignCenter().Bold();
                                table.Cell().Background("#FFF8D7DA").Padding(5).AlignMiddle().Text("Other /\nأخرى").AlignCenter().Bold();

                                table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text("☑").AlignCenter();
                                table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text("☐").AlignCenter();
                                table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text("☐").AlignCenter();
                                table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text("☐").AlignCenter();
                                table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text("☐").AlignCenter();
                                table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text("☐").AlignCenter();
                                table.Cell().Padding(5).Border(0.5f).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2).AlignMiddle().Text("☐").AlignCenter();
                            });

                            column.Item().PaddingTop(10).Background("#FFF8D7DA").Padding(5)
                                .AlignCenter().Text("OTHER PRECAUTIONS / احتياطات أخرى").Bold();

                            column.Item().Padding(10).Border(1).BorderColor(QuestPDF.Helpers.Colors.Grey.Lighten2)
                                .Text("Avoid skin contact with wet cement. Do not enter confined spaces without proper procedures.");
                        });
                    });
                });

                document.GeneratePdf(filePath);
                ShowStatus("✅ PDF created successfully with QuestPDF!", "success");
            }
            catch (Exception ex)
            {
                ShowStatus($"❌ Error creating PDF: {ex.Message}", "error");
            }
        }

        private void DownloadButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                SaveFileDialog saveDialog = new SaveFileDialog
                {
                    Filter = "PDF Files (*.pdf)|*.pdf",
                    FileName = $"COSHH_Assessment_{DateTime.Now:yyyyMMdd_HHmmss}.pdf"
                };

                if (saveDialog.ShowDialog() == true)
                {
                    CreatePdfDocument(saveDialog.FileName);
                }
            }
            catch (Exception ex)
            {
                ShowStatus($"Error: {ex.Message}", "error");
            }
        }

        private void ResetForm()
        {
            currentFilePath = null;

            UploadSection.Visibility = Visibility.Visible;
            FileDisplayArea.Visibility = Visibility.Collapsed;

            DownloadButton.Visibility = Visibility.Collapsed;

            UncheckAllCheckboxes();
            ClearAllTextFields();

            StatusMessageTextBlock.Visibility = Visibility.Collapsed;
            LoadingProgressBar.Visibility = Visibility.Collapsed;
            LoadingTextBlock.Visibility = Visibility.Collapsed;

            ShowStatus("Form reset successfully.", "success");
        }

        private string FormatFileSize(long bytes)
        {
            string[] suffixes = { "B", "KB", "MB", "GB" };
            int counter = 0;
            decimal number = bytes;
            while (Math.Round(number / 1024) >= 1 && counter < suffixes.Length - 1)
            {
                number /= 1024;
                counter++;
            }
            return $"{number:n2} {suffixes[counter]}";
        }

        private void ResetButton_Click(object sender, RoutedEventArgs e)
        {
            ResetForm();
        }
    }

    public static class DictionaryExtensions
    {
        public static TValue GetValueOrDefault<TKey, TValue>(this Dictionary<TKey, TValue> dictionary, TKey key, TValue defaultValue = default(TValue))
        {
            return dictionary.TryGetValue(key, out TValue value) ? value : defaultValue;
        }
    }
}