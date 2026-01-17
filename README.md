

# 💻 FTS Operator GUI: OpenTAP Production Test Interface

The **FTS Operator GUI** is a robust Windows application built using **Windows Presentation Foundation (WPF)**. It serves as a dedicated, user-friendly interface for efficiently executing and monitoring **OpenTAP Test Plans** in a production or manufacturing environment.


## Overview

FTS Operator Graphical User Interface (GUI) is an open‑source application designed to run OpenTAP TestPlans in a production environment. This Windows WPF application is intentionally simple, requiring minimal operator training.

Operators can select the TestPlan to execute, start the test, and follow its progress in real time. The live log window displays OpenTAP output, and the Test Execution panel clearly indicates which steps pass and which fail.

Originally, the plan was to use the Keysight Test Automation Editor with the Community License to run the TestPlans associated with the First Test Station (FTS) project. However, the Keysight Editor is a development tool—not a production tool. While it is excellent for creating TestPlans or debugging defective DUTs (Devices Under Test), it is too flexible and complex for routine production use.

Based on more than 30 years of experience in production test engineering—and with the help of modern AI tools—the decision was made to create a dedicated operator‑focused GUI. The result is a streamlined, production‑ready application.

Designed primarily for the FTS project, most testing and validation has been performed using the custom InterconnectIO plugin developed for this environment. This application is open source and intended to help small businesses access better tools for production testing.


The Operator GUI is stand alone and could run for an USB key.


## ✨ Key Features

### 1. 🖼️ Modern User Interface (UI)

* **Technology:** Built on the Windows Presentation Foundation (WPF) framework.
* **Design:** Designed using the popular **Material Design in XAML** library for a clean, modern, and professional aesthetic.

### 2. 🧪 Test Execution Support

* **Test Plan Selection (TapPlan):** OpenTAP Test Plans, saved as `.TapPlan` files, are the primary method used to select and initiate testing sequences.
* **Configuration (TapSetting):** The hardware environment and Device Under Test (DUT) configuration are dynamically defined by reading the associated **TapSettings** file, ensuring consistency across test runs.

### 3. 🏷️ Production Readiness & Traceability

* **Serial Number Integration:** The application strongly encourages the use of **Serial Numbers**, which serve as the key identifier for comprehensive **production traceability** and logging.
* **Plugin Validation:** Automates test sequences, validates the presence of necessary OpenTAP plugins, and provides clear warnings to operators if required plugins are missing before execution begins.

### 4. 📊 Real-time Monitoring

* **Live Log Display:** Enables **live reading** of the primary OpenTAP log file (`Latest.txt`), displaying real-time status updates and test results directly in the dedicated Status Box (RichTextBox) of the GUI.

### 5. 🎨 Customization

* **Dynamic Logo Loading:** Allows integration of a custom **Company Logo** (recommended size: 200x100) to visually associate the application with the manufacturing company.






FTS_OperatorGUI/
├── Assets/             # Icons, images, logo.png
├── Views/              # XAML views
├── ViewModels/         # MVVM view models
├── Logging/            # Log collectors & OpenTAP integrations
├── Services/           # File readers, plugin checkers
└── FTS_OperatorGUI.csproj



## 🚀 Getting Started

### Prerequisites

To build and run the FTS Operator GUI, you will need:

* Windows OS (for WPF compatibility)
* .NET Framework / .NET Core SDK (Specify version if known, e.g., `.NET 6.0 SDK or later`)
* OpenTAP Framework Installation (Minimum required version: X.X)

### Installation / Usage

1.  Clone the repository:
    ```bash
    git clone [Your Repository URL]
    ```
2.  Open the solution file (`FTSOperatorGUI.sln`) in Visual Studio.
3.  Build the solution (F7).
4.  Run the application, ensuring your OpenTAP environment is properly configured.

---

## 🤝 How to Contribute

We welcome and encourage contributions from the community to make the FTS Operator GUI even better!

If you have suggestions, bug reports, or want to contribute code, please follow these steps:

1.  **Fork** the repository.
2.  Create a new feature branch (`git checkout -b feature/AmazingFeature`).
3.  Commit your changes (`git commit -m 'Add some AmazingFeature'`).
4.  Push to the branch (`git push origin feature/AmazingFeature`).
5.  Open a **Pull Request** explaining your changes.

We appreciate all your efforts and collaboration!

---

## 📄 License

This project is licensed under the **MIT License**.

See the `LICENSE` file for more details.


### Requirements

Windows 10 or 11
.NET 9.0
OpenTAP installed
Required OpenTAP plugins for your test sequences
Access to OpenTAP session logs (Latest.txt)

### 🚀 Installation

Clone the repository:

git clone https://github.com/<YourRepo>/FTS_OperatorGUI

Open with Visual Studio Code or Visual Studio.

Restore NuGet packages.

Build and run.

### How to Add a Custom Logo

Place your logo file in:

FTS_OperatorGUI/Picture/logo.png

Recommended size: 200 × 100 pixels max.