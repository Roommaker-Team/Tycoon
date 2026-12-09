using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Unhyeongung.Tycoon
{
    internal sealed partial class TycoonOperationsUI
    {
        private readonly RectTransform pausePanel;
        private readonly TMP_Text pauseInfo, pauseMessage;
        private readonly Button resumeButton, loadButton;
        private Action resumeGame, saveGame, loadGame, returnToTitle;

        internal void ShowPause(string info, Action resume, Action save, Action load, Action title)
        {
            resumeGame = resume; saveGame = save; loadGame = load; returnToTitle = title;
            ShowPanel(pausePanel);
            pauseInfo.text = info;
            SetPauseMessage("");
            resumeButton.Select();
        }

        internal void SetPauseMessage(string message)
        {
            pauseMessage.text = message;
            loadButton.interactable = TycoonSaveFile.Exists;
        }
    }

    public sealed partial class TycoonDayController
    {
        private bool paused, previousAudioPause, confirmTitle;
        private float previousTimeScale;
        private bool confirmLoad;

        private void PauseGame()
        {
            if (paused) return;
            previousTimeScale = Time.timeScale;
            previousAudioPause = AudioListener.pause;
            paused = true;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            confirmTitle = confirmLoad = false;
            SetCursorLocked(false);
            operationsUI.ShowPause($"{Day}일차  ·  잔액 {operations.Cash:N0}원", ResumeGame, SaveGame, LoadGame, ReturnToTitle);
            RefreshHud();
        }

        private void RestorePauseClock()
        {
            if (!paused) return;
            Time.timeScale = previousTimeScale;
            AudioListener.pause = previousAudioPause;
            paused = false;
        }

        private void ResumeGame()
        {
            RestorePauseClock();
            HideOperations();
            RefreshHud();
        }

        private void SaveGame()
        {
            confirmLoad = confirmTitle = false;
            try
            {
                TycoonSaveFile.Write(CaptureGame());
                operationsUI.SetPauseMessage($"{Day}일차 진행 상황을 이 컴퓨터에 저장했습니다.");
            }
            catch (Exception error)
            {
                Debug.LogWarning("게임 저장 실패: " + error.Message);
                operationsUI.SetPauseMessage("현재 진행 상황을 파일에 저장하지 못했습니다.");
            }
        }

        private TycoonGameSave CaptureGame() => new TycoonGameSave
        {
            Version = TycoonSaveFile.Version, Day = Day, Phase = Phase, Remaining = RemainingOpenSeconds,
            Player = player.transform.position, Yaw = yaw, Pitch = pitch, VerticalSpeed = verticalSpeed,
            PlayerHeight = player.height, EyeHeight = eyeHeight,
            OpenDoors = FindObjectsByType<TycoonPalaceDoor>()
                .Where(door => door.IsOpen).Select(door => door.BuildingName).ToArray(),
            DoorClosePending = tourEntranceClosePending, RandomState = UnityEngine.Random.state,
            Economy = operations.CaptureState(), Cleaning = cleaning.CaptureState(), Visitors = visitors.CaptureState(),
            Delivery = delivery.CaptureState(), Staff = staff.CaptureState(), Landscape = winterLandscape.CaptureState()
        };

        private void LoadGame()
        {
            confirmTitle = false;
            if (!TycoonSaveFile.TryRead(out var data, out var message) || !data.IsValid(operationConfig))
            {
                operationsUI.SetPauseMessage(string.IsNullOrEmpty(message) ? "이 버전에서 읽을 수 없는 저장 파일입니다." : message);
                return;
            }
            if (!confirmLoad)
            {
                confirmLoad = true;
                string source = string.IsNullOrEmpty(message) ? "저장" : "백업";
                operationsUI.SetPauseMessage($"{data.Day}일차 {source}을 불러올까요? 불러오기를 한 번 더 누르세요.");
                return;
            }
            TycoonSaveFile.ReturnPoint = CaptureGame();
            TycoonSaveFile.Pending = data;
            RestorePauseClock();
            SceneManager.LoadScene(gameObject.scene.name);
        }

        private void ReturnToTitle()
        {
            confirmLoad = false;
            if (!confirmTitle)
            {
                confirmTitle = true;
                operationsUI.SetPauseMessage("저장 이후 진행을 끝낼까요? ‘시작 화면으로’ 버튼을 한 번 더 누르세요.");
                return;
            }
            TycoonSaveFile.Pending = TycoonSaveFile.ReturnPoint = null;
            RestorePauseClock();
            SceneManager.LoadScene("MainMenu");
        }

        private void RestorePendingSave()
        {
            var data = TycoonSaveFile.Pending;
            TycoonSaveFile.Pending = null;
            if (data == null) return;
            var returnPoint = TycoonSaveFile.ReturnPoint;
            TycoonSaveFile.ReturnPoint = null;
            try
            {
                if (!data.IsValid(operationConfig)) throw new System.IO.InvalidDataException("현재 게임과 저장 형식이 다릅니다.");
                ApplyGame(data);
                if (!string.IsNullOrEmpty(TycoonSaveFile.Notice))
                {
                    PauseGame();
                    operationsUI.SetPauseMessage(TycoonSaveFile.Notice);
                    TycoonSaveFile.Notice = null;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("게임 복원 실패: " + e.Message);
                TycoonSaveFile.Notice = "이 저장 파일을 현재 게임에서 복원할 수 없습니다.";
                TycoonSaveFile.Pending = returnPoint;
                SceneManager.LoadScene(returnPoint == null ? "MainMenu" : gameObject.scene.name);
            }
        }

        private void ApplyGame(TycoonGameSave data)
        {
            Day = data.Day; Phase = data.Phase; RemainingOpenSeconds = data.Remaining;
            operations.RestoreState(data.Economy);
            PrepareWeather();
            winterLandscape.RestoreState(data.Landscape);
            cleaning.RestoreState(data.Cleaning);
            foreach (var door in FindObjectsByType<TycoonPalaceDoor>())
                door.TrySetOpen(Array.IndexOf(data.OpenDoors, door.BuildingName) >= 0);
            tourEntranceClosePending = data.DoorClosePending;
            player.enabled = false;
            player.height = data.PlayerHeight;
            player.center = Vector3.up * (data.PlayerHeight * .5f);
            player.transform.position = data.Player;
            yaw = data.Yaw; pitch = data.Pitch; eyeHeight = data.EyeHeight; verticalSpeed = data.VerticalSpeed;
            player.enabled = true;
            ApplyFirstPersonView();
            visitors.RestoreState(data.Visitors);
            delivery.RestoreState(data.Delivery);
            staff.RestoreState(data.Staff, Phase == DayPhase.Open);
            UnityEngine.Random.state = data.RandomState;
            Physics.SyncTransforms();
            if (Phase == DayPhase.AfterClosing) ShowOperations();
        }
    }
}
