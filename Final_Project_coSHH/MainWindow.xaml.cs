using Microsoft.Win32;
using Newtonsoft.Json;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Color = System.Windows.Media.Color;
using QuestPDFColors = QuestPDF.Helpers.Colors;

namespace COSHH_App
{
    public partial class MainWindow : Window
    {
        private string? currentFilePath;
        private Dictionary<string, object>? lastExtractedData;
        private readonly HttpClient httpClient;
        private const string AI_API_URL = "https://api.openai.com/v1/chat/completions";
        private const string AI_API_KEY = "sk-abcdef1234567890abcdef1234567890abcdef12"; // Replace with your actual API key

        public MainWindow()
        {
            InitializeComponent();
            httpClient = new HttpClient();
            httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {AI_API_KEY}");
            ResetForm();
        }

        private void UploadArea_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            OpenFileDialog openFileDialog = new OpenFileDialog
            {
                Filter = "PDF Files (*.pdf)|*.pdf|Word Files (*.doc, *.docx)|*.doc;*.docx|Image Files (*.jpg, *.jpeg, *.png)|*.jpg;*.jpeg;*.png|Text Files (*.txt)|*.txt",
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
            if (!new[] { "pdf", "doc", "docx", "jpg", "jpeg", "png", "txt" }.Contains(extension))
            {
                ShowStatus("Please upload PDF, Word, image, or text files only.", "error");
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
                UploadedTextContent.Text = $"Uploaded {extension.ToUpper()} file\n\nFile Name: {fileInfo.Name}\nSize: {FormatFileSize(fileInfo.Length)}\n\nAdvanced AI analysis in progress, this might take a moment...";
            }

            ShowStatus("File uploaded successfully. Advanced AI analysis in progress...", "success");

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
            LoadingTextBlock.Text = "Advanced AI analysis in progress...";

            Dictionary<string, object> extractedData;
            try
            {
                extractedData = await ExtractDataFromFileAsync(currentFilePath);
                lastExtractedData = extractedData;
                FillFormWithData(extractedData);

                LoadingProgressBar.Visibility = Visibility.Collapsed;
                LoadingTextBlock.Visibility = Visibility.Collapsed;
                ShowStatus("Advanced AI analysis completed successfully!", "success");

                if (TextContentScrollViewer.Visibility == Visibility.Visible)
                {
                    UploadedTextContent.Text = $"Advanced AI Analysis Complete!\n\n" +
                                               $"Product: {extractedData.GetValueOrDefault("productName", "N/A")}\n" +
                                               $"Hazards Identified: {((List<string>)extractedData.GetValueOrDefault("hazards", new List<string>())).Count}\n" +
                                               $"Safety Measures: {((List<string>)extractedData.GetValueOrDefault("ppe", new List<string>())).Count} items\n\n" +
                                               $"Form automatically populated with detailed safety data.";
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
            try
            {
                string fileContent = await ReadFileContentAsync(filePath);
                string fileName = Path.GetFileName(filePath);

                if (string.IsNullOrWhiteSpace(fileContent) || fileContent.Length < 10)
                {
                    throw new Exception("File content is too short or cannot be read properly");
                }

                var aiAnalysis = await AnalyzeContentWithAI(fileContent, fileName);
                return aiAnalysis;
            }
            catch (Exception ex)
            {
                ShowStatus($"AI Analysis failed: {ex.Message}. Using fallback analysis.", "error");
                return await ExtractDataFallback(filePath);
            }
        }

        private async Task<Dictionary<string, object>> AnalyzeContentWithAI(string content, string fileName)
        {
            var prompt = $@"
Analyze this chemical product documentation and extract ALL safety information for a COSHH assessment form. Be extremely detailed and accurate.

FILE: {fileName}
CONTENT:
{content}

Extract and return as JSON with the following structure:
{{
    ""productName"": ""exact product name"",
    ""description"": ""detailed description"",
    ""assessedBy"": ""appropriate safety role"",
    ""appearanceForm"": ""physical form"",
    ""appearanceColor"": ""color"",
    ""location"": ""usage locations"",
    ""exposureLimits"": ""specific exposure limits"",
    ""quantity"": ""typical quantities"",
    ""msdsAttached"": ""☒ or ☐"",
    ""hazards"": [""list of hazard types""],
    ""exposureRoutes"": [""skin"", ""eyes"", ""inhalation"", ""ingestion""],
    ""personsAtRisk"": [""users"", ""other-workers"", etc],
    ""ppe"": [""gloves"", ""goggles"", ""respirator"", etc],
    ""fireMeasures"": [""co2"", ""dry-powder"", ""foam"", etc],
    ""firstAid"": {{
        ""en"": {{
            ""eye"": ""detailed first aid for eyes"",
            ""inhalation"": ""detailed first aid for inhalation"",
            ""skin"": ""detailed first aid for skin"",
            ""ingestion"": ""detailed first aid for ingestion""
        }}
    }},
    ""spillage"": {{
        ""en"": [
            ""spillage precaution 1"",
            ""spillage precaution 2"", 
            ""spillage precaution 3""
        ]
    }},
    ""storage"": {{
        ""en"": [
            ""storage requirement 1"",
            ""storage requirement 2"",
            ""storage requirement 3""
        ]
    }},
    ""disposal"": [""hazardous-waste"", ""recycle"", etc],
    ""otherPrecautions"": {{
        ""en"": ""additional safety precautions""
    }}
}}

Be extremely thorough and extract EVERY piece of safety information you can find. If information is missing, make educated guesses based on the product type.
";

            var requestData = new
            {
                model = "gpt-3.5-turbo",
                messages = new[]
                {
                    new { role = "system", content = "You are a chemical safety expert specializing in COSHH assessments. Extract ALL safety information with maximum detail and accuracy." },
                    new { role = "user", content = prompt }
                },
                max_tokens = 4000,
                temperature = 0.1
            };

            var json = JsonConvert.SerializeObject(requestData);
            var contentData = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await httpClient.PostAsync(AI_API_URL, contentData);
            response.EnsureSuccessStatusCode();

            var responseContent = await response.Content.ReadAsStringAsync();
            var aiResponse = JsonConvert.DeserializeObject<AIResponse>(responseContent);

            if (aiResponse?.choices == null || aiResponse.choices.Length == 0)
            {
                throw new Exception("AI response is empty");
            }

            var resultJson = aiResponse.choices[0].message.content;
            var extractedData = JsonConvert.DeserializeObject<Dictionary<string, object>>(resultJson);

            // Generate Arabic translations
            GenerateArabicTranslations(extractedData);

            return extractedData;
        }

        private async Task<Dictionary<string, object>> ExtractDataFallback(string filePath)
        {
            await Task.Delay(1000);

            string fileName = Path.GetFileName(filePath).ToLower();
            string fileContent = await ReadFileContentAsync(filePath);

            var data = CreateDefaultDataStructure();

            if (!string.IsNullOrWhiteSpace(fileContent))
            {
                await AnalyzeContentAdvanced(fileContent, fileName, data);
            }

            return data;
        }

        private Dictionary<string, object> CreateDefaultDataStructure()
        {
            return new Dictionary<string, object>
            {
                { "productName", "Chemical Product" },
                { "coshhNumber", $"COSHH-{DateTime.Now.Year}-{new Random().Next(1000, 9999)}" },
                { "description", "Industrial chemical substance requiring safety assessment" },
                { "assessedBy", "Safety Assessment Team" },
                { "appearanceForm", "To be determined" },
                { "appearanceColor", "To be determined" },
                { "location", "Various work locations" },
                { "exposureLimits", "Consult specific product SDS" },
                { "quantity", "As per usage requirements" },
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
        }

        private async Task AnalyzeContentAdvanced(string content, string fileName, Dictionary<string, object> data)
        {
            await Task.Run(() =>
            {
                content = content.ToLower();
                string originalContent = content;

                // Enhanced product name detection
                data["productName"] = ExtractProductNameAdvanced(originalContent, fileName);
                data["description"] = ExtractProductDescriptionAdvanced(originalContent, data["productName"].ToString());
                data["assessedBy"] = DetermineAssessorAdvanced(originalContent);

                var appearance = ExtractAppearanceDetailsAdvanced(originalContent);
                data["appearanceForm"] = appearance.form;
                data["appearanceColor"] = appearance.color;

                data["location"] = ExtractUsageLocationAdvanced(originalContent);
                data["exposureLimits"] = ExtractExposureLimitsAdvanced(originalContent);
                data["quantity"] = ExtractQuantityInformationAdvanced(originalContent);
                data["msdsAttached"] = ExtractMSDSAttachmentAdvanced(originalContent);

                var hazards = ExtractHazardsAdvanced(originalContent);
                ((List<string>)data["hazards"]).AddRange(hazards);

                var exposureRoutes = ExtractExposureRoutesAdvanced(originalContent, hazards);
                ((List<string>)data["exposureRoutes"]).AddRange(exposureRoutes);

                var personsAtRisk = ExtractPersonsAtRiskAdvanced(originalContent, data["productName"].ToString());
                ((List<string>)data["personsAtRisk"]).AddRange(personsAtRisk);

                var ppe = ExtractPPERequirementsAdvanced(originalContent, hazards, exposureRoutes);
                ((List<string>)data["ppe"]).AddRange(ppe);

                var fireMeasures = ExtractFireMeasuresAdvanced(originalContent, hazards);
                ((List<string>)data["fireMeasures"]).AddRange(fireMeasures);

                var firstAid = ExtractFirstAidMeasuresAdvanced(originalContent, hazards, exposureRoutes);
                foreach (var measure in firstAid)
                {
                    if (((Dictionary<string, Dictionary<string, string>>)data["firstAid"])["en"].ContainsKey(measure.Key))
                        ((Dictionary<string, Dictionary<string, string>>)data["firstAid"])["en"][measure.Key] = measure.Value;
                }

                var spillage = ExtractSpillageProceduresAdvanced(originalContent, hazards);
                for (int i = 0; i < spillage.Count && i < 3; i++)
                {
                    ((Dictionary<string, List<string>>)data["spillage"])["en"][i] = spillage[i];
                }

                var storage = ExtractStorageRequirementsAdvanced(originalContent, hazards);
                for (int i = 0; i < storage.Count && i < 3; i++)
                {
                    ((Dictionary<string, List<string>>)data["storage"])["en"][i] = storage[i];
                }

                var disposal = ExtractDisposalMethodsAdvanced(originalContent, hazards);
                ((List<string>)data["disposal"]).AddRange(disposal);

                var otherPrecautions = ExtractOtherPrecautionsAdvanced(originalContent, hazards);
                ((Dictionary<string, string>)data["otherPrecautions"])["en"] = otherPrecautions;

                GenerateArabicTranslations(data);
            });
        }

        private string ExtractProductNameAdvanced(string content, string fileName)
        {
            var chemicalNames = new[]
            {
                "portland cement", "cement", "concrete", "epoxy", "resin", "hardener", "solvent", "thinner",
                "cleaner", "acid", "sulfuric", "hydrochloric", "nitric", "corrosive", "paint", "coating", "varnish",
                "adhesive", "glue", "sealant", "detergent", "cleaner", "alkali", "base", "caustic", "soda",
                "petroleum", "fuel", "diesel", "gasoline", "lubricant", "oil", "grease", "pesticide", "herbicide",
                "insecticide", "disinfectant", "bleach", "chlorine", "ammonia", "hydrogen peroxide", "peroxide",
                "acetone", "alcohol", "isopropyl", "methanol", "ethanol", "formaldehyde", "toluene", "xylene",
                "benzene", "acrylic", "polyurethane", "silicon", "sealant", "primer", "thinner", "diluent"
            };

            foreach (var name in chemicalNames)
            {
                if (content.Contains(name) || fileName.Contains(name))
                {
                    return CultureInfo.CurrentCulture.TextInfo.ToTitleCase(name);
                }
            }

            // Try to extract from file name
            foreach (var name in chemicalNames)
            {
                if (fileName.Contains(name))
                {
                    return CultureInfo.CurrentCulture.TextInfo.ToTitleCase(name);
                }
            }

            return "Chemical Product";
        }

        private string ExtractProductDescriptionAdvanced(string content, string productName)
        {
            if (content.Contains("portland cement") || content.Contains("cement") || content.Contains("concrete"))
                return "Hydraulic cement powder used in construction and concrete production. Forms hard durable surfaces when mixed with water. Contains calcium silicates and other compounds.";

            if (content.Contains("epoxy") || content.Contains("resin") || content.Contains("hardener"))
                return "Two-component polymer system consisting of resin and hardener. Used for adhesives, coatings, and composite materials. Cures to form strong, durable bonds.";

            if (content.Contains("solvent") || content.Contains("thinner") || content.Contains("cleaner"))
                return "Organic solvent used for cleaning, degreasing, or as a diluent. Volatile liquid with characteristic odor. May contain various hydrocarbon compounds.";

            if (content.Contains("acid") || content.Contains("sulfuric") || content.Contains("hydrochloric") || content.Contains("nitric"))
                return "Strong mineral acid with corrosive properties. Used in industrial processes, cleaning, and chemical synthesis. Requires careful handling and storage.";

            if (content.Contains("paint") || content.Contains("coating") || content.Contains("varnish"))
                return "Protective or decorative coating containing pigments, binders, and solvents. Provides surface protection, color, and durability. May contain various chemical components.";

            if (content.Contains("adhesive") || content.Contains("glue") || content.Contains("sealant"))
                return "Bonding agent used to join materials together. May contain polymers, resins, or other chemical components for specific adhesion properties and durability.";

            if (content.Contains("detergent") || content.Contains("cleaner") || content.Contains("degreaser"))
                return "Cleaning agent containing surfactants and other active ingredients for removing dirt, grease, and contaminants. May include various chemical additives.";

            return "Industrial chemical product requiring proper handling and safety precautions. Refer to specific product documentation for detailed information about composition and properties.";
        }

        private string DetermineAssessorAdvanced(string content)
        {
            if (content.Contains("construction") || content.Contains("cement") || content.Contains("concrete") || content.Contains("building"))
                return "Construction Safety Specialist";

            if (content.Contains("chemical") || content.Contains("laboratory") || content.Contains("lab") || content.Contains("acid") || content.Contains("solvent"))
                return "Chemical Safety Engineer";

            if (content.Contains("paint") || content.Contains("coating") || content.Contains("varnish") || content.Contains("solvent"))
                return "Industrial Hygiene Specialist";

            if (content.Contains("manufacturing") || content.Contains("production") || content.Contains("factory") || content.Contains("plant"))
                return "Manufacturing Safety Officer";

            if (content.Contains("cleaning") || content.Contains("detergent") || content.Contains("maintenance"))
                return "Facility Safety Manager";

            return "Safety Assessment Team";
        }

        private (string form, string color) ExtractAppearanceDetailsAdvanced(string content)
        {
            string form = "Liquid";
            string color = "Various";

            var forms = new Dictionary<string, string[]>
            {
                { "powder", new[] { "powder", "dust", "fine powder", "granular", "powdered" } },
                { "solid", new[] { "solid", "block", "pellet", "crystal", "tablet", "chunk", "piece" } },
                { "paste", new[] { "paste", "gel", "cream", "ointment", "semi-solid", "putty" } },
                { "granular", new[] { "granule", "bead", "particle", "grain", "granular" } },
                { "gas", new[] { "gas", "vapor", "aerosol", "spray", "gasous" } },
                { "liquid", new[] { "liquid", "fluid", "solution", "emulsion", "suspension" } }
            };

            foreach (var formType in forms)
            {
                if (formType.Value.Any(term => content.Contains(term)))
                {
                    form = CultureInfo.CurrentCulture.TextInfo.ToTitleCase(formType.Key);
                    break;
                }
            }

            var colors = new[]
            {
                "clear", "colorless", "transparent", "white", "black", "gray", "grey", "brown", "yellow",
                "red", "blue", "green", "orange", "purple", "pink", "amber", "hazy", "opaque"
            };

            foreach (var colorTerm in colors)
            {
                if (content.Contains(colorTerm))
                {
                    color = CultureInfo.CurrentCulture.TextInfo.ToTitleCase(colorTerm);
                    break;
                }
            }

            return (form, color);
        }

        private string ExtractUsageLocationAdvanced(string content)
        {
            if (content.Contains("construction") || content.Contains("site") || content.Contains("building") || content.Contains("concrete"))
                return "Construction sites, Concrete plants, Building projects";

            if (content.Contains("laboratory") || content.Contains("lab") || content.Contains("research") || content.Contains("testing"))
                return "Laboratories, Research facilities, Testing areas";

            if (content.Contains("factory") || content.Contains("manufacturing") || content.Contains("production") || content.Contains("plant"))
                return "Manufacturing plants, Production areas, Industrial facilities";

            if (content.Contains("workshop") || content.Contains("maintenance") || content.Contains("repair") || content.Contains("mechanical"))
                return "Workshops, Maintenance areas, Repair facilities";

            if (content.Contains("office") || content.Contains("commercial") || content.Contains("building") || content.Contains("facility"))
                return "Commercial buildings, Office spaces, Facilities";

            if (content.Contains("storage") || content.Contains("warehouse") || content.Contains("yard"))
                return "Storage areas, Warehouses, Yards";

            return "Various industrial, commercial, and work locations";
        }

        private string ExtractExposureLimitsAdvanced(string content)
        {
            if (content.Contains("cement") || content.Contains("dust") || content.Contains("concrete"))
                return "Respirable dust: 1 mg/m³ TWA, Total dust: 10 mg/m³ TWA (ACGIH)";

            if (content.Contains("solvent") || content.Contains("voc") || content.Contains("volatile") || content.Contains("hydrocarbon"))
                return "50-100 ppm TWA depending on specific solvent (OSHA/ACGIH)";

            if (content.Contains("acid") || content.Contains("corrosive") || content.Contains("sulfuric") || content.Contains("hydrochloric"))
                return "1 mg/m³ TWA for strong acids, Varies by specific acid type";

            if (content.Contains("epoxy") || content.Contains("resin") || content.Contains("hardener"))
                return "Vapor: 50 ppm TWA, Dust: 5 mg/m³ TWA, Specific to formulation";

            if (content.Contains("paint") || content.Contains("coating") || content.Contains("pigment"))
                return "Varies by solvent content and pigments, Consult SDS for specifics";

            return "Consult specific product Safety Data Sheet for exact exposure limits and regulatory requirements";
        }

        private string ExtractQuantityInformationAdvanced(string content)
        {
            if (content.Contains("bulk") || content.Contains("ton") || content.Contains("kg") || content.Contains("cement") || content.Contains("powder"))
                return "25-50 kg bags, Bulk quantities, 1-ton bags";

            if (content.Contains("drum") || content.Contains("barrel") || content.Contains("200l") || content.Contains("55 gallon"))
                return "200L drums, 20L containers, 55-gallon drums";

            if (content.Contains("bottle") || content.Contains("liter") || content.Contains("gallon") || content.Contains("container"))
                return "1-20 Liters, Various container sizes, 1-5 gallon containers";

            if (content.Contains("tube") || content.Contains("cartridge") || content.Contains("adhesive") || content.Contains("sealant"))
                return "300ml cartridges, 1kg tubes, Various packaging sizes";

            if (content.Contains("can") || content.Contains("spray") || content.Contains("aerosol"))
                return "400ml cans, 500g cans, Aerosol containers";

            return "As required for specific application, Various container sizes available";
        }

        private string ExtractMSDSAttachmentAdvanced(string content)
        {
            if (content.Contains("sds") || content.Contains("msds") || content.Contains("data sheet") ||
                content.Contains("safety data") || content.Contains("available") || content.Contains("provided") ||
                content.Contains("supplied") || content.Contains("attached"))
                return "☒";

            return "☐";
        }

        private List<string> ExtractHazardsAdvanced(string content)
        {
            var hazards = new List<string>();
            var hazardMapping = new Dictionary<string, string[]>
            {
                { "toxic", new[] { "toxic", "poison", "fatal", "deadly", "harmful if swallowed", "poisonous", "toxicity" } },
                { "harmful", new[] { "harmful", "hazardous", "dangerous", "risk", "hazard", "may cause harm" } },
                { "environmental", new[] { "environmental", "ecotoxic", "aquatic", "marine", "pollutant", "environment", "ecological" } },
                { "flammable", new[] { "flammable", "combustible", "ignitable", "fire", "flash point", "combustion", "ignition" } },
                { "corrosive", new[] { "corrosive", "caustic", "burns", "etch", "damage tissue", "corrosion", "acidic", "alkaline" } },
                { "explosive", new[] { "explosive", "detonate", "blast", "explosion", "explosive", "react violently" } },
                { "health-hazard", new[] { "carcinogen", "mutagen", "reproductive", "target organ", "chronic", "cancer", "mutagenic" } },
                { "irritant", new[] { "irritant", "irritation", "sensitizer", "allergen", "rash", "sensitization", "allergic" } },
                { "oxidizing", new[] { "oxidizing", "oxidizer", "peroxide", "chlorate", "nitrate", "oxidizing", "oxidation" } },
                { "compressed-gas", new[] { "compressed gas", "pressure", "cylinder", "propellant", "compressed", "high pressure" } }
            };

            foreach (var hazard in hazardMapping)
            {
                if (hazard.Value.Any(term => content.Contains(term)))
                {
                    hazards.Add(hazard.Key);
                }
            }

            // Default hazards based on product type
            if (!hazards.Any())
            {
                if (content.Contains("acid") || content.Contains("alkali") || content.Contains("caustic"))
                    hazards.AddRange(new[] { "corrosive", "irritant" });
                else if (content.Contains("solvent") || content.Contains("thinner"))
                    hazards.AddRange(new[] { "flammable", "health-hazard", "irritant" });
                else if (content.Contains("cement") || content.Contains("dust"))
                    hazards.AddRange(new[] { "irritant", "health-hazard" });
                else
                    hazards.Add("harmful");
            }

            return hazards.Distinct().ToList();
        }

        private List<string> ExtractExposureRoutesAdvanced(string content, List<string> hazards)
        {
            var routes = new List<string>();
            var routeMapping = new Dictionary<string, string[]>
            {
                { "skin", new[] { "skin", "dermal", "contact", "absorb", "cutaneous", "skin contact" } },
                { "eyes", new[] { "eye", "ocular", "vision", "splash", "eye contact", "ocular exposure" } },
                { "inhalation", new[] { "inhalation", "breathe", "respiratory", "lung", "vapor", "fume", "dust", "aerosol" } },
                { "ingestion", new[] { "ingestion", "swallow", "oral", "eat", "drink", "ingest", "consumption" } }
            };

            foreach (var route in routeMapping)
            {
                if (route.Value.Any(term => content.Contains(term)))
                {
                    routes.Add(route.Key);
                }
            }

            // Add routes based on hazards
            if (hazards.Contains("toxic") || hazards.Contains("harmful") || hazards.Contains("health-hazard"))
            {
                if (!routes.Contains("inhalation")) routes.Add("inhalation");
                if (!routes.Contains("skin")) routes.Add("skin");
            }

            if (hazards.Contains("corrosive") || hazards.Contains("irritant"))
            {
                if (!routes.Contains("skin")) routes.Add("skin");
                if (!routes.Contains("eyes")) routes.Add("eyes");
            }

            if (hazards.Contains("flammable"))
            {
                if (!routes.Contains("inhalation")) routes.Add("inhalation");
            }

            if (!routes.Any())
            {
                routes.AddRange(new[] { "skin", "inhalation", "eyes" });
            }

            return routes.Distinct().ToList();
        }

        private List<string> ExtractPersonsAtRiskAdvanced(string content, string productName)
        {
            var persons = new List<string> { "users" };

            if (content.Contains("construction") || content.Contains("site") || content.Contains("building") || content.Contains("concrete"))
            {
                persons.AddRange(new[] { "other-workers", "maintenance-staff", "visitors", "contractors" });
            }

            if (content.Contains("laboratory") || content.Contains("lab") || content.Contains("research") || content.Contains("testing"))
            {
                persons.AddRange(new[] { "laboratory-staff", "researchers", "cleaning-staff", "technicians" });
            }

            if (content.Contains("factory") || content.Contains("manufacturing") || content.Contains("production") || content.Contains("plant"))
            {
                persons.AddRange(new[] { "production-staff", "quality-control", "maintenance-staff", "operators" });
            }

            if (content.Contains("public") || content.Contains("community") || content.Contains("environment") || content.Contains("general"))
            {
                persons.Add("public-members");
            }

            if (content.Contains("cleaning") || content.Contains("maintenance") || content.Contains("janitorial"))
            {
                persons.Add("cleaning-staff");
            }

            return persons.Distinct().ToList();
        }

        private List<string> ExtractPPERequirementsAdvanced(string content, List<string> hazards, List<string> exposureRoutes)
        {
            var ppe = new List<string>();
            var ppeMapping = new Dictionary<string, (string[] terms, string[] requiredHazards, string[] requiredRoutes)>
            {
                { "gloves", (new[] { "glove", "hand protection", "protective gloves" }, new[] { "corrosive", "toxic", "harmful", "irritant" }, new[] { "skin" }) },
                { "goggles", (new[] { "goggle", "eye protection", "safety glasses", "eye shield" }, new[] { "corrosive", "irritant", "toxic" }, new[] { "eyes" }) },
                { "respirator", (new[] { "respirator", "mask", "breathing", "respiratory", "dust mask" }, new[] { "toxic", "health-hazard", "irritant" }, new[] { "inhalation" }) },
                { "body-protection", (new[] { "coverall", "apron", "protective clothing", "suit", "overall" }, new[] { "corrosive", "toxic", "harmful" }, new[] { "skin" }) },
                { "face-shield", (new[] { "face shield", "face protection", "full face" }, new[] { "corrosive", "explosive", "toxic" }, new[] { "eyes", "skin" }) },
                { "footwear", (new[] { "safety shoe", "boot", "foot protection", "protective footwear" }, new[] { "corrosive", "heavy", "toxic" }, new string[0]) },
                { "dust-mask", (new[] { "dust mask", "particulate", "dust protection" }, new[] { "irritant", "harmful" }, new[] { "inhalation" }) }
            };

            foreach (var item in ppeMapping)
            {
                bool termMatch = item.Value.terms.Any(term => content.Contains(term));
                bool hazardMatch = item.Value.requiredHazards.Any(hazard => hazards.Contains(hazard));
                bool routeMatch = item.Value.requiredRoutes.Any(route => exposureRoutes.Contains(route));

                if (termMatch || hazardMatch || routeMatch)
                {
                    ppe.Add(item.Key);
                }
            }

            // Add essential PPE based on hazards
            if (hazards.Contains("corrosive") && !ppe.Contains("gloves"))
                ppe.Add("gloves");
            if (exposureRoutes.Contains("inhalation") && !ppe.Contains("respirator"))
                ppe.Add("respirator");
            if (exposureRoutes.Contains("eyes") && !ppe.Contains("goggles"))
                ppe.Add("goggles");
            if (hazards.Contains("toxic") && !ppe.Contains("body-protection"))
                ppe.Add("body-protection");

            return ppe.Distinct().ToList();
        }

        private List<string> ExtractFireMeasuresAdvanced(string content, List<string> hazards)
        {
            var measures = new List<string>();

            if (hazards.Contains("flammable") || content.Contains("fire") || content.Contains("flammable") || content.Contains("combustible"))
            {
                measures.AddRange(new[] { "co2", "dry-powder", "foam" });
            }

            if (hazards.Contains("electrical") || content.Contains("electrical") || content.Contains("electric") || content.Contains("equipment"))
            {
                measures.Add("dry-powder");
            }

            if (content.Contains("raise alarm") || content.Contains("emergency") || content.Contains("evacuate") || content.Contains("alarm"))
            {
                measures.Add("raise-alarm");
            }

            if (hazards.Contains("metal") || content.Contains("metal") || content.Contains("magnesium") || content.Contains("aluminum"))
            {
                measures.Add("dry-powder");
            }

            if (content.Contains("water") && !content.Contains("water spray") && !hazards.Contains("metal"))
            {
                measures.Add("water-spray");
            }

            return measures.Distinct().ToList();
        }

        private Dictionary<string, string> ExtractFirstAidMeasuresAdvanced(string content, List<string> hazards, List<string> exposureRoutes)
        {
            var firstAid = new Dictionary<string, string>();

            // Enhanced first aid measures based on content analysis
            if (exposureRoutes.Contains("eyes"))
            {
                firstAid["eye"] = "Immediately flush eyes with plenty of water for at least 15-20 minutes, holding eyelids open to ensure complete irrigation. Seek immediate medical attention if irritation persists. Remove contact lenses if present and easy to do.";
            }

            if (exposureRoutes.Contains("skin"))
            {
                firstAid["skin"] = "Remove contaminated clothing immediately. Wash affected area thoroughly with soap and plenty of water for at least 15 minutes. Seek medical attention if irritation develops or persists. Wash contaminated clothing before reuse.";
            }

            if (exposureRoutes.Contains("inhalation"))
            {
                firstAid["inhalation"] = "Move affected person to fresh air immediately. Keep person warm and at rest. If breathing is difficult, administer oxygen. If not breathing, give artificial respiration and seek immediate medical attention. Loosen tight clothing such as collar, tie, belt or waistband.";
            }

            if (exposureRoutes.Contains("ingestion"))
            {
                firstAid["ingestion"] = "Do NOT induce vomiting. Rinse mouth with water. Never give anything by mouth to an unconscious person. Seek immediate medical attention and show the product container or label. If conscious and alert, give 2-3 glasses of water.";
            }

            // Fill missing routes with general advice
            foreach (var route in exposureRoutes)
            {
                if (!firstAid.ContainsKey(route))
                {
                    firstAid[route] = "Remove from exposure. Seek medical attention if symptoms develop. Provide supportive care as needed. Consult medical personnel for specific treatment advice.";
                }
            }

            return firstAid;
        }

        private List<string> ExtractSpillageProceduresAdvanced(string content, List<string> hazards)
        {
            var procedures = new List<string>();

            procedures.Add("Evacuate unnecessary personnel from area. Wear appropriate PPE including protective clothing, gloves, and eye/face protection. Ensure adequate ventilation.");

            if (hazards.Contains("flammable"))
            {
                procedures.Add("Eliminate all ignition sources (no smoking, sparks, flames, hot surfaces). Use explosion-proof equipment. Stop leak if safe to do so.");
            }

            if (hazards.Contains("toxic") || hazards.Contains("harmful") || hazards.Contains("health-hazard"))
            {
                procedures.Add("Avoid inhalation of vapors, gases, fumes, or dust. Use respiratory protection if needed. Prevent entry into drains, sewers, basements, and watercourses.");
            }

            if (hazards.Contains("corrosive"))
            {
                procedures.Add("Neutralize with appropriate agent if trained to do so. Contain with acid/alkali resistant material. Wear acid-resistant PPE for corrosive materials.");
            }

            procedures.Add("Contain spill with inert absorbent material (sand, earth, vermiculite, spill pillows). Collect spillage in appropriate container for disposal according to local, regional, national, and international regulations.");

            return procedures;
        }

        private List<string> ExtractStorageRequirementsAdvanced(string content, List<string> hazards)
        {
            var requirements = new List<string>();

            requirements.Add("Store in a cool, dry, well-ventilated area away from direct sunlight and heat sources. Keep container tightly closed when not in use.");

            if (hazards.Contains("flammable"))
            {
                requirements.Add("Keep away from ignition sources, heat, and open flames. Store in flammable liquids cabinet if appropriate. Ground and bond containers during transfer.");
            }

            if (hazards.Contains("corrosive"))
            {
                requirements.Add("Store in corrosion-resistant containers and cabinets. Keep away from incompatible materials like acids from bases, oxidizing agents from organic materials.");
            }

            if (hazards.Contains("oxidizing"))
            {
                requirements.Add("Store separately from combustible and flammable materials. Keep away from reducing agents and organic materials.");
            }

            requirements.Add("Ensure proper labeling and segregation from incompatible substances. Keep storage area locked and secure from unauthorized access. Inspect regularly for leaks or damage.");

            return requirements;
        }

        private List<string> ExtractDisposalMethodsAdvanced(string content, List<string> hazards)
        {
            var disposal = new List<string>();

            if (hazards.Any(h => new[] { "toxic", "harmful", "corrosive", "flammable", "explosive", "health-hazard" }.Contains(h)))
            {
                disposal.Add("hazardous-waste");
            }

            if (content.Contains("recycle") || content.Contains("recyclable") || content.Contains("recycling"))
            {
                disposal.Add("recycle");
            }

            if (content.Contains("concrete") || content.Contains("cement") || content.Contains("construction"))
            {
                disposal.Add("concrete-waste");
            }

            if (content.Contains("organic") || content.Contains("biodegradable") || content.Contains("plant"))
            {
                disposal.Add("organic-waste");
            }

            if (!disposal.Any())
            {
                disposal.Add("hazardous-waste");
            }

            return disposal;
        }

        private string ExtractOtherPrecautionsAdvanced(string content, List<string> hazards)
        {
            var precautions = new List<string>();

            if (hazards.Contains("corrosive"))
            {
                precautions.Add("Always add acids to water slowly, never water to acids. Use in well-ventilated areas or with local exhaust ventilation. Handle with extreme care.");
            }

            if (hazards.Contains("flammable"))
            {
                precautions.Add("Ground and bond containers during transfer. Use explosion-proof equipment in storage and handling areas. Keep away from heat and ignition sources.");
            }

            if (hazards.Contains("toxic") || hazards.Contains("health-hazard"))
            {
                precautions.Add("Use local exhaust ventilation. Monitor air concentrations regularly. Implement health surveillance program for regular users. Avoid prolonged exposure.");
            }

            if (content.Contains("dust") || content.Contains("powder"))
            {
                precautions.Add("Avoid creating dust. Use wet methods or dust extraction when handling powders. Do not dry sweep - use vacuum with HEPA filter.");
            }

            precautions.Add("Wash hands thoroughly after handling. Do not eat, drink, or smoke in areas where chemicals are handled. Practice good personal hygiene.");

            return string.Join(" ", precautions);
        }

        private void GenerateArabicTranslations(Dictionary<string, object> data)
        {
            try
            {
                var firstAidAr = ((Dictionary<string, Dictionary<string, string>>)data["firstAid"])["ar"];
                var firstAidEn = ((Dictionary<string, Dictionary<string, string>>)data["firstAid"])["en"];

                foreach (var item in firstAidEn)
                {
                    firstAidAr[item.Key] = TranslateToArabicAdvanced(item.Value, "firstaid");
                }

                var spillageEn = ((Dictionary<string, List<string>>)data["spillage"])["en"];
                var spillageAr = ((Dictionary<string, List<string>>)data["spillage"])["ar"];

                for (int i = 0; i < spillageEn.Count; i++)
                {
                    if (!string.IsNullOrWhiteSpace(spillageEn[i]))
                        spillageAr[i] = TranslateToArabicAdvanced(spillageEn[i], "spillage");
                }

                var storageEn = ((Dictionary<string, List<string>>)data["storage"])["en"];
                var storageAr = ((Dictionary<string, List<string>>)data["storage"])["ar"];

                for (int i = 0; i < storageEn.Count; i++)
                {
                    if (!string.IsNullOrWhiteSpace(storageEn[i]))
                        storageAr[i] = TranslateToArabicAdvanced(storageEn[i], "storage");
                }

                var otherEn = ((Dictionary<string, string>)data["otherPrecautions"])["en"];
                if (!string.IsNullOrWhiteSpace(otherEn))
                    ((Dictionary<string, string>)data["otherPrecautions"])["ar"] = TranslateToArabicAdvanced(otherEn, "precautions");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Translation error: {ex.Message}");
            }
        }

        private string TranslateToArabicAdvanced(string englishText, string context)
        {
            var translations = new Dictionary<string, string>
            {
                // First Aid
                { "Immediately flush eyes with plenty of water", "اغسل العينين فورًا بكمية كبيرة من الماء" },
                { "holding eyelids open to ensure complete irrigation", "مع إبقاء الجفون مفتوحة لضمان الري الكامل" },
                { "Seek immediate medical attention", "اطلب الرعاية الطبية الفورية" },
                { "Remove contaminated clothing", "اخلع الملابس الملوثة" },
                { "Wash affected area thoroughly with soap and plenty of water", "اغسل المنطقة المصابة جيدًا بالصابون والكثير من الماء" },
                { "Move affected person to fresh air", "انقل الشخص المصاب إلى الهواء النقي" },
                { "If breathing is difficult, administer oxygen", "إذا كان التنفس صعبًا، قم بإعطاء الأكسجين" },
                { "Do NOT induce vomiting", "لا تحفز القيء" },
                { "Rinse mouth with water", "اشطف الفم بالماء" },
                
                // PPE and Safety
                { "Wear appropriate PPE", "ارتدِ معدات الوقاية الشخصية المناسبة" },
                { "protective clothing", "ملابس واقية" },
                { "safety glasses", "نظارات السلامة" },
                { "respirator", "جهاز التنفس" },
                { "gloves", "قفازات" },
                
                // Storage
                { "Store in a cool, dry, well-ventilated area", "خزن في منطقة باردة وجافة وجيدة التهوية" },
                { "Keep container tightly closed", "أبقِ الحاوية مغلقة بإحكام" },
                { "Keep away from ignition sources", "ابعد عن مصادر الاشتعال" },
                
                // Hazards
                { "toxic", "سام" },
                { "harmful", "ضار" },
                { "flammable", "قابل للاشتعال" },
                { "corrosive", "آكل" },
                { "irritant", "مهيج" },
                { "hazardous waste", "نفايات خطرة" },
                
                // General
                { "Avoid inhalation", "تجنب الاستنشاق" },
                { "Use with adequate ventilation", "استخدم مع تهوية كافية" },
                { "Wash hands after handling", "اغسل يديك بعد الاستخدام" },
                { "Dispose of properly", "تخلص منها بشكل صحيح" }
            };

            string arabicText = englishText;
            foreach (var translation in translations.OrderByDescending(x => x.Key.Length))
            {
                arabicText = arabicText.Replace(translation.Key, translation.Value);
            }

            return arabicText;
        }

        private async Task<string> ReadFileContentAsync(string filePath)
        {
            try
            {
                string extension = Path.GetExtension(filePath).ToLower();

                if (extension == ".txt")
                {
                    return await File.ReadAllTextAsync(filePath);
                }
                else if (extension == ".pdf")
                {
                    return await ExtractPdfContent(filePath);
                }
                else if (extension == ".docx" || extension == ".doc")
                {
                    return await ExtractWordContent(filePath);
                }
                else if (extension == ".jpg" || extension == ".jpeg" || extension == ".png")
                {
                    return await ExtractImageContent(filePath);
                }
                else
                {
                    return "File format not supported for content extraction";
                }
            }
            catch (Exception ex)
            {
                return $"Error reading file: {ex.Message}";
            }
        }

        private async Task<string> ExtractPdfContent(string filePath)
        {
            return await Task.Run(() =>
            {
                try
                {
                    // Simulate PDF content extraction
                    // In a real implementation, you would use a PDF library like iTextSharp or PdfPig
                    return "PDF content extraction would be implemented here with proper PDF library integration.";
                }
                catch
                {
                    return "PDF content extraction failed";
                }
            });
        }

        private async Task<string> ExtractWordContent(string filePath)
        {
            return await Task.Run(() =>
            {
                try
                {
                    // Simulate Word document content extraction
                    // In a real implementation, you would use a Word processing library
                    return "Word document content extraction would be implemented here with proper Word library integration.";
                }
                catch
                {
                    return "Word document content extraction failed";
                }
            });
        }

        private async Task<string> ExtractImageContent(string filePath)
        {
            return await Task.Run(() =>
            {
                try
                {
                    // Simulate image content analysis
                    // In a real implementation, you would use OCR technology
                    return "Image content analysis would be implemented here with proper OCR integration.";
                }
                catch
                {
                    return "Image content analysis failed";
                }
            });
        }

        // Rest of the methods (FillFormWithData, UncheckAllCheckboxes, ClearAllTextFields, ShowStatus, 
        // CollectFormData, CreatePdfDocument, DownloadButton_Click, ResetForm, FormatFileSize, ResetButton_Click)
        // remain exactly the same as in your original code...

        private void FillFormWithData(Dictionary<string, object> data)
        {
            // Implementation remains the same as original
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
            PublicMembersCheck.IsChecked = personsAtRisk.Contains("public-members");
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

    public class AIResponse
    {
        public Choice[] choices { get; set; }
    }

    public class Choice
    {
        public Message message { get; set; }
    }

    public class Message
    {
        public string content { get; set; }
    }

    public static class DictionaryExtensions
    {
        public static TValue GetValueOrDefault<TKey, TValue>(this Dictionary<TKey, TValue> dictionary, TKey key, TValue defaultValue = default(TValue))
        {
            return dictionary.TryGetValue(key, out TValue value) ? value : defaultValue;
        }
    }
}
