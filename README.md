

## Overview
# 💻 FTS Operator GUI: OpenTAP Production Test Interface

The **FTS Operator GUI** is a robust Windows application built using **Windows Presentation Foundation (WPF)**. It serves as a dedicated, user-friendly interface for efficiently executing and monitoring **OpenTAP Test Plans** in a production or manufacturing environment.

<img src="Images/Operator_empty.png" width="400">


## 📋 Overview

FTS Operator Graphical User Interface (GUI) is an open-source application designed to run OpenTAP TestPlans in a production environment. This Windows WPF application is intentionally simple, requiring minimal operator training.

Operators can select the TestPlan to execute, start the test, and follow its progress in real time. The live log window displays OpenTAP output, and the Test Execution panel clearly indicates which steps pass and which fail.

Originally, the plan was to use the Keysight Test Automation Editor with the Community License to run the TestPlans associated with the First Test Station (FTS) project. However, the Keysight Editor is a development tool—not a production tool. While it is excellent for creating TestPlans or debugging defective DUTs (Devices Under Test), it is too flexible and complex for routine production use.

Based on my years of experience in production test engineering—and with the help of modern AI tools—the decision was made to create a dedicated operator-focused GUI. The result is a streamlined, production-ready application.


<img src="Images/Operator_full.png" width="400">

Designed primarily for the FTS project, most testing and validation has been performed using the custom InterconnectIO plugin developed for this environment. This application is open source and intended to help small businesses access better tools for production testing.

## ✨ Key Features

### 1. 🖼️ Modern User Interface (UI)

* **Technology:** Built on the Windows Presentation Foundation (WPF) framework
* **Design:** Designed using the popular **Material Design in XAML** library for a clean, modern, and professional aesthetic
* **Themes:** Themes: Modern color themes allow users to switch between light and dark backgrounds

### 2. 🧪 Test Execution Support

* **Test Plan Selection (TapPlan):** OpenTAP Test Plans, saved as `.TapPlan` files, are the primary method used to select and initiate testing sequences
* **Configuration (TapSetting):** The hardware environment and Device Under Test (DUT) configuration are dynamically defined by reading the associated **TapSettings** file, ensuring consistency across test runs
* **Integration** TapSettings can be integrated into TapPlan by using a special test step to load a single file (.TapPlan) that contains all information 

### 3. 🏷️ Production Readiness & Traceability

* **Serial Number Integration:** The application strongly encourages the use of **Serial Numbers**, which serve as the key identifier for comprehensive **production traceability** and logging
* **Plugin Validation:** Automates test sequences, validates the presence of necessary OpenTAP plugins, and provides clear warnings to operators if required plugins are missing before 
execution begins
* **Result Publishing** The application can save results to a local folder and/or a network folder, with automatic queuing if the network is unavailable. This requires the configuration step  **Setup Results Data** from FTS_InterconnectIOBox plugin

### 4. 📊 Real-time Monitoring

* **Test Progress Tracking:** Visual indicators show pass/fail status for each test step with detailed metrics including values and limit comparisons
* **Result Summary:**  Clear pass/fail counters with debug, info, warning, and error message tracking. Real-time execution messages from OpenTAP listeners are sent to the status box where messages can be filtered by type

### 5. 🎨 Customization

* **Dynamic Logo Loading:** Allows integration of a custom **Company Logo** (recommended size: 200x100) to visually associate the application with the manufacturing company


## 🚀 Getting Started

### Quick Method

To run FTS Operator GUI, you need:

* **Windows 10 or 11**
* **OpenTAP** installed ([https://opentap.io/downloads](https://opentap.io/downloads))
* Install the latest version of `FTS_OperatorGUI.x.x.x.TapPackage`
* Run `FTS_OperatorGUI.exe` located in your OpenTAP installation directory (typically `C:\Program Files\OpenTAP`)

> **Note:** Keysight offers an automation package that includes OpenTAP, the Editor, and instrument drivers. If you plan to communicate with SCPI instruments, it's recommended to install the latest [PathWave Test Automation package](https://www.keysight.com/gb/en/lib/software-detail/computer-software/pathwave-test-automation-2796935.html) instead of the standalone OpenTAP package.


### Installation

1. Clone the repository:
   ```bash
   git clone https://github.com/FirstTestStation/FTS_OperatorGUI
   ```

2. Open with **Visual Studio** or **Visual Studio Code**

3. Restore NuGet packages

4. Build and run the application

5. Execute **Publish** to generate new TapPackage


### Configuration

#### How to Add a Custom Logo

Place your logo file in:
```
Package/FTS_OperatorGUI/Picture/logo.png
```
**Recommended size:** 200 × 100 pixels max

## 📖 Usage

1. **Select Settings:** Choose the `.TapSettings` file for your hardware configuration
2. **Select TestPlan:** Choose the `.TapPlan` file for your test sequence
3. **Enter Serial Number:** Type or scan the DUT serial number for traceability
4. **Start Test:** Click the green play button to begin test execution
5. **Monitor Progress:** Watch real-time test step results and log output
6. **Review Results:** Check the pass/fail indicator and detailed step results

> **Note:**  
> Example test cases, including `.TapSettings` and `.TapPlan` files, are available in the FirstTestStation repository.


## 🤝 How to Contribute

We welcome and encourage contributions from the community to make the FTS Operator GUI even better!

If you have suggestions, bug reports, or want to contribute code, please follow these steps:

1. **Fork** the repository
2. Create a new feature branch (`git checkout -b feature/AmazingFeature`)
3. Commit your changes (`git commit -m 'Add some AmazingFeature'`)
4. Push to the branch (`git push origin feature/AmazingFeature`)
5. Open a **Pull Request** explaining your changes

We appreciate all your efforts and collaboration!

## 📄 License

This project is licensed under the **MIT License**.

See the `LICENSE` file for more details.

## 🙏 Acknowledgments

* Thanks to Keysight for the Community License of the Test Automation Editor

