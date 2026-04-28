using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;
using System;
using System.IO;
using System.Collections.Generic;
using UnityEditorInternal;

public class QAPanelWindow : EditorWindow
{
    private Vector2 scrollPosition;
    private string currentScene = "None";
    private string currentStatus = "Ready";
    private string lastScreenshot = "None";
    private enum CaptureSource
    {
        GameCamera,
        SceneView
    }

    private CaptureSource captureSource = CaptureSource.GameCamera;

    private string testCaseID = "";
    private string testCaseName = "";

    private string bugLocation = "";
    private string stepsToReproduce = "1. \n2. \n3. ";
    private string expectedResult = "";
    private string actualResult = "";
    private string bugNotes = "";

    private string GetSelectedTestID()
    {
        if (string.IsNullOrWhiteSpace(testCaseID))
            return "NO-ID";

        return testCaseID.Trim();
    }

    private string GetSelectedTestName()
    {
        if (string.IsNullOrWhiteSpace(testCaseName))
            return "No Test Name";

        return testCaseName.Trim();
    }

    private string logFolderPath;
    private string screenshotFolderPath;
    private string logFilePath;
    private string bugTaskFilePath;
    private string newBugTaskText = "";

    [Serializable]
    private class BugTask
    {
        public string title;
        public bool fixedDone;
        public string createdTime;
    }

    [Serializable]
    private class BugTaskList
    {
        public List<BugTask> tasks = new List<BugTask>();
    }

    private BugTaskList bugTasks = new BugTaskList();
    private string projectRootPath;

    [MenuItem("Window/QA Panel")]
    public static void ShowWindow()
    {
        GetWindow<QAPanelWindow>("QA Panel");
    }

    private void UpdateOverlay()
    {

    }

    private void ClearBugReportForm()
    {
        testCaseID = "";
        testCaseName = "";
        bugLocation = "";
        stepsToReproduce = "1. \n2. \n3. ";
        expectedResult = "";
        actualResult = "";
        bugNotes = "";
        currentStatus = "Ready";
    }
    private void OnEnable()
    {
        projectRootPath = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        screenshotFolderPath = Path.Combine(projectRootPath, "QA_Screenshots");
        logFolderPath = Path.Combine(projectRootPath, "QA_Logs");
        logFilePath = Path.Combine(logFolderPath, "QA_Log.txt");
        bugTaskFilePath = Path.Combine(logFolderPath, "BugTasks.json");

        LoadBugTasks();

        EnsureDirectoriesExist();
    }

    private void EnsureDirectoriesExist()
    {
        if (!Directory.Exists(screenshotFolderPath))
        {
            Directory.CreateDirectory(screenshotFolderPath);
        }

        if (!Directory.Exists(logFolderPath))
        {
            Directory.CreateDirectory(logFolderPath);
        }
    }

    private Color GetStatusColor()
    {
        if (currentStatus == "PASS")
            return Color.green;

        if (currentStatus == "FAIL")
            return Color.red;

        if (currentStatus == "INVESTIGATE")
            return new Color(1f, 0.6f, 0f);

        if (currentStatus == "Screenshot Captured")
            return new Color(0.3f, 0.8f, 1f);

        return Color.white;
    }

    private void OnGUI()
    {
        currentScene = SceneManager.GetActiveScene().name;
        UpdateOverlay();

        float leftPanelWidth = 300f;
        float buttonWidth = 220f;

        float screenshotButtonHeight = 26f;
        float normalButtonHeight = 22f;
        float smallButtonHeight = 22f;

        GUIStyle buttonTextStyle = new GUIStyle(EditorStyles.miniButton);
        buttonTextStyle.normal.textColor = Color.white;
        buttonTextStyle.hover.textColor = Color.white;
        buttonTextStyle.active.textColor = Color.white;
        buttonTextStyle.focused.textColor = Color.white;
        buttonTextStyle.fontStyle = FontStyle.Bold;
        buttonTextStyle.alignment = TextAnchor.MiddleCenter;

        GUIStyle taskLabelStyle = new GUIStyle(EditorStyles.label);
        taskLabelStyle.wordWrap = true;

        bool DrawButton(string text, float height)
        {
            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();

            bool clicked = GUILayout.Button(
                text,
                buttonTextStyle,
                GUILayout.Width(buttonWidth),
                GUILayout.Height(height),
                GUILayout.ExpandWidth(false)
            );

            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();

            return clicked;
        }

        scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition, false, true);

        EditorGUILayout.BeginHorizontal();

        // =========================
        // LEFT PANEL: Controls
        // =========================
        EditorGUILayout.BeginVertical(GUILayout.Width(leftPanelWidth));

        GUILayout.Space(10);
        GUILayout.Label("QA CONTROL PANEL", EditorStyles.boldLabel);

        GUILayout.Space(5);
        EditorGUILayout.LabelField("", GUI.skin.horizontalSlider);

        GUILayout.Label("Current Scene:");
        EditorGUILayout.SelectableLabel(currentScene, GUILayout.Height(18));

        string mode = EditorApplication.isPlaying ? "PLAY MODE" : "EDIT MODE";
        GUILayout.Label("Editor Mode: " + mode);

        GUILayout.Space(8);

        GUILayout.Label("Test Case", EditorStyles.boldLabel);

        testCaseID = EditorGUILayout.TextField("Test ID", testCaseID);
        testCaseName = EditorGUILayout.TextField("Test Name", testCaseName);
        bugLocation = EditorGUILayout.TextField("Bug Location", bugLocation);

        captureSource = (CaptureSource)EditorGUILayout.EnumPopup("Capture Source", captureSource);

        GUIStyle statusStyle = new GUIStyle(EditorStyles.label);
        statusStyle.normal.textColor = GetStatusColor();
        GUILayout.Label("Status: " + currentStatus, statusStyle);

        GUILayout.Label("Last Screenshot:");
        EditorGUILayout.SelectableLabel(lastScreenshot, GUILayout.Height(34));

        GUILayout.Space(10);
        EditorGUILayout.LabelField("", GUI.skin.horizontalSlider);

        GUILayout.Label("Actions", EditorStyles.boldLabel);

        GUI.backgroundColor = new Color(0.2f, 0.45f, 1f);

        if (DrawButton("Capture Game", screenshotButtonHeight))
        {
            TakeScreenshot(false);
        }

        if (DrawButton("Capture Scene", screenshotButtonHeight))
        {
            TakeScreenshot(true);
        }

        GUILayout.Space(6);

        GUI.backgroundColor = Color.green;
        if (DrawButton("PASS", normalButtonHeight))
        {
            currentStatus = "PASS";
            WriteLog("PASS");
            UpdateOverlay();
        }

        GUI.backgroundColor = Color.red;
        if (DrawButton("FAIL", normalButtonHeight))
        {
            currentStatus = "FAIL";
            WriteLog("FAIL");
            UpdateOverlay();
        }

        GUI.backgroundColor = new Color(1f, 0.55f, 0f);
        if (DrawButton("Investigate", normalButtonHeight))
        {
            currentStatus = "INVESTIGATE";
            WriteLog("INVESTIGATE");
            UpdateOverlay();
        }

        GUI.backgroundColor = Color.white;

        GUILayout.Space(6);

        GUILayout.Label("BUG REPORT DETAILS", EditorStyles.boldLabel);

        GUILayout.Label("Steps to Reproduce");
        stepsToReproduce = EditorGUILayout.TextArea(
            stepsToReproduce,
            GUILayout.Height(80)
        );

        GUILayout.Label("Expected Result");
        expectedResult = EditorGUILayout.TextArea(
            expectedResult,
            GUILayout.Height(55)
        );

        GUILayout.Label("Actual Result");
        actualResult = EditorGUILayout.TextArea(
            actualResult,
            GUILayout.Height(55)
        );

        GUILayout.Label("Notes");
        bugNotes = EditorGUILayout.TextArea(
            bugNotes,
            GUILayout.Height(55)
        );

        if (DrawButton("Create Bug Report", normalButtonHeight))
        {
            CreateBugReport();
        }

        if (DrawButton("Clear Form", normalButtonHeight))
        {
            ClearBugReportForm();
        }

        if (DrawButton("Open Screenshot Folder", smallButtonHeight))
        {
            OpenFolder(screenshotFolderPath);
        }

        if (DrawButton("Open Log Folder", smallButtonHeight))
                {
                    OpenFolder(logFolderPath);
                }      

        GUILayout.Space(10);
        EditorGUILayout.LabelField("", GUI.skin.horizontalSlider);

        EditorGUILayout.EndVertical();

        GUILayout.Space(12);

        // =========================
        // RIGHT PANEL: Bug Tracker / Log
        // =========================
        EditorGUILayout.BeginVertical(GUILayout.ExpandWidth(true));

        GUILayout.Space(10);
        GUILayout.Label("BUG FIX TRACKER", EditorStyles.boldLabel);

        GUILayout.Space(5);
        EditorGUILayout.LabelField("", GUI.skin.horizontalSlider);

        if (GUILayout.Button("Import Tasks From QA Log", GUILayout.Height(24)))
        {
            ImportTasksFromLog();
        }

        GUILayout.Space(6);

        newBugTaskText = EditorGUILayout.TextField("New Bug Task", newBugTaskText);

        if (GUILayout.Button("Add Bug Task", GUILayout.Height(24)))
        {
            if (!string.IsNullOrWhiteSpace(newBugTaskText))
            {
                bugTasks.tasks.Add(new BugTask
                {
                    title = newBugTaskText,
                    fixedDone = false,
                    createdTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
                });

                newBugTaskText = "";
                SaveBugTasks();
            }
        }

        GUILayout.Space(8);
        EditorGUILayout.LabelField("", GUI.skin.horizontalSlider);

        GUILayout.Label("Tasks", EditorStyles.boldLabel);

        int removeIndex = -1;

        for (int i = 0; i < bugTasks.tasks.Count; i++)
        {
            EditorGUILayout.BeginHorizontal();

            bool newFixed = EditorGUILayout.Toggle(
                bugTasks.tasks[i].fixedDone,
                GUILayout.Width(20)
            );

            if (newFixed != bugTasks.tasks[i].fixedDone)
            {
                bugTasks.tasks[i].fixedDone = newFixed;
                SaveBugTasks();
            }

            GUILayout.Label(
                bugTasks.tasks[i].title,
                taskLabelStyle,
                GUILayout.ExpandWidth(true)
            );

            if (GUILayout.Button("Delete", GUILayout.Width(70), GUILayout.Height(22)))
            {
                removeIndex = i;
            }

            EditorGUILayout.EndHorizontal();

            GUILayout.Space(3);
        }

        if (removeIndex != -1)
        {
            bugTasks.tasks.RemoveAt(removeIndex);
            SaveBugTasks();
        }

        EditorGUILayout.EndVertical();

        EditorGUILayout.EndHorizontal();

        GUI.backgroundColor = Color.white;

        EditorGUILayout.EndScrollView();

        Repaint();
    }

    private void TakeScreenshot(bool useSceneView)
    {
        EnsureDirectoriesExist();

        string sceneName = SceneManager.GetActiveScene().name;
        string testID = GetSelectedTestID();
        string timeStamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");

        string editorMode = EditorApplication.isPlaying ? "PLAY_MODE" : "EDIT_MODE";
        string sourceName = useSceneView ? "SceneView" : "GameCamera";

        string fileName = sceneName + "_" + testID + "_" + editorMode + "_" + sourceName + "_" + timeStamp + ".png";
        string fullPath = Path.Combine(screenshotFolderPath, fileName);
        fullPath = Path.GetFullPath(fullPath);

        Debug.Log("Capture Source: " + sourceName);

        if (useSceneView)
        {
            CaptureSceneView(fullPath);
        }
        else
        {
            CaptureGameCamera(fullPath);
        }

        lastScreenshot = fileName;
        currentStatus = "Screenshot Captured";

        WriteLog("SCREENSHOT: " + fileName);
    }

    private void CaptureGameCamera(string fullPath)
    {
        Camera cam = Camera.main;

        if (cam == null)
        {
            Debug.LogError("No Main Camera found. Please tag your camera as MainCamera.");
            return;
        }

        CaptureFromCamera(cam, fullPath, 1920, 1080);
    }

    private void CaptureSceneView(string fullPath)
    {
        SceneView sceneView = SceneView.lastActiveSceneView;

        if (sceneView == null || sceneView.camera == null)
        {
            Debug.LogError("No active Scene View found. Click the Scene tab first.");
            return;
        }

        Camera sceneCamera = sceneView.camera;

        int width = 1920;
        int height = 1080;

        RenderTexture rt = new RenderTexture(width, height, 24);
        Texture2D screenshot = new Texture2D(width, height, TextureFormat.RGB24, false);

        RenderTexture previousRT = RenderTexture.active;
        RenderTexture previousCameraRT = sceneCamera.targetTexture;

        sceneCamera.targetTexture = rt;
        RenderTexture.active = rt;

        sceneCamera.Render();

        screenshot.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        screenshot.Apply();

        byte[] bytes = screenshot.EncodeToPNG();
        File.WriteAllBytes(fullPath, bytes);

        sceneCamera.targetTexture = previousCameraRT;
        RenderTexture.active = previousRT;

        DestroyImmediate(rt);
        DestroyImmediate(screenshot);

        Debug.Log("Scene View screenshot saved to: " + fullPath);
    }

    private void CaptureFromCamera(Camera cam, string fullPath, int width, int height)
    {
        RenderTexture rt = new RenderTexture(width, height, 24);
        Texture2D screenshot = new Texture2D(width, height, TextureFormat.RGB24, false);

        RenderTexture previousRT = RenderTexture.active;
        RenderTexture previousCameraRT = cam.targetTexture;

        cam.targetTexture = rt;
        RenderTexture.active = rt;

        cam.Render();

        screenshot.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        screenshot.Apply();

        byte[] bytes = screenshot.EncodeToPNG();
        File.WriteAllBytes(fullPath, bytes);

        cam.targetTexture = previousCameraRT;
        RenderTexture.active = previousRT;

        DestroyImmediate(rt);
        DestroyImmediate(screenshot);
    }

    private void WriteLog(string result)
    {
        EnsureDirectoriesExist();

        string sceneName = SceneManager.GetActiveScene().name;
        string testID = GetSelectedTestID();
        string testName = GetSelectedTestName();
        string timeStamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        string editorMode = EditorApplication.isPlaying ? "PLAY MODE" : "EDIT MODE";

        string logEntry = "[" + timeStamp + "] "
                + editorMode + " | "
                + sceneName + " | "
                + testID + " | "
                + testName + " | "
                + result;

        File.AppendAllText(logFilePath, logEntry + Environment.NewLine);

        Debug.Log("QA Log: " + logEntry);
        if (result == "FAIL" || result == "INVESTIGATE")
        {
            string taskTitle = sceneName + " | " + testID + " | " + testName;
            AddBugTaskFromLog(taskTitle);
        }
    }

    private void ImportTasksFromLog()
    {
        EnsureDirectoriesExist();

        if (!File.Exists(logFilePath))
        {
            Debug.LogWarning("No QA_Log.txt found.");
            return;
        }

        string[] lines = File.ReadAllLines(logFilePath);

        foreach (string line in lines)
        {
            if (line.Contains("FAIL") || line.Contains("INVESTIGATE"))
            {
                AddBugTaskFromLog(line);
            }
        }

        Debug.Log("Imported bug tasks from QA log.");
    }

    private void CreateBugReport()
    {
        EnsureDirectoriesExist();

        string sceneName = SceneManager.GetActiveScene().name;
        string testID = GetSelectedTestID();
        string testName = GetSelectedTestName();
        string editorMode = EditorApplication.isPlaying ? "PLAY MODE" : "EDIT MODE";
        string timeStamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");

        string bugReportFileName = "BugReport_" + sceneName + "_" + testID + "_" + timeStamp + ".txt";
        string bugReportPath = Path.Combine(logFolderPath, bugReportFileName);

        string reportContent =
            "BUG REPORT\n" +
            "========================\n" +
            "Scene: " + sceneName + "\n" +
            "Editor Mode: " + editorMode + "\n" +
            "Test ID: " + testID + "\n" +
            "Test Name: " + testName + "\n" +
            "Bug Location: " + bugLocation + "\n" +
            "Status: " + currentStatus + "\n" +
            "Last Screenshot: " + lastScreenshot + "\n" +
            "Screenshot Folder: " + screenshotFolderPath + "\n" +
            "Time: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\n" +
            "========================\n\n" +
            "Steps to Reproduce:\n" +
            stepsToReproduce + "\n\n" +
            "Expected Result:\n" +
            expectedResult + "\n\n" +
            "Actual Result:\n" +
            actualResult + "\n\n" +
            "Notes:\n" +
            bugNotes + "\n";

        File.WriteAllText(bugReportPath, reportContent);

        WriteLog("BUG REPORT CREATED: " + bugReportFileName);
        Debug.Log("Bug report created: " + bugReportPath);
    }

    private void AddBugTaskFromLog(string title)
    {
        if (string.IsNullOrWhiteSpace(title))
            return;

        foreach (BugTask task in bugTasks.tasks)
        {
            if (task.title == title)
                return;
        }

        bugTasks.tasks.Add(new BugTask
        {
            title = title,
            fixedDone = false,
            createdTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
        });

        SaveBugTasks();
    }

    private void SaveBugTasks()
    {
        EnsureDirectoriesExist();

        string json = JsonUtility.ToJson(bugTasks, true);
        File.WriteAllText(bugTaskFilePath, json);
    }

    private void LoadBugTasks()
    {
        EnsureDirectoriesExist();

        if (File.Exists(bugTaskFilePath))
        {
            string json = File.ReadAllText(bugTaskFilePath);
            bugTasks = JsonUtility.FromJson<BugTaskList>(json);

            if (bugTasks == null)
            {
                bugTasks = new BugTaskList();
            }
        }
    }

    private void OpenFolder(string folderPath)
    {
        if (!Directory.Exists(folderPath))
        {
            Directory.CreateDirectory(folderPath);
        }

        EditorUtility.RevealInFinder(folderPath);
    }
}