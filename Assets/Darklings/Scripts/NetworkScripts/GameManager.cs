using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityGGPO;

namespace SharedGame
{

    public abstract class GameManager : MonoBehaviour
    {
        private static GameManager _instance;

        public static GameManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = FindObjectOfType<GameManager>();
                }
                return _instance;
            }
        }

        public event Action<StatusInfo> OnStatus;

        public event Action<bool> OnRunningChanged;

        public event Action OnInit;

        public event Action OnStateChanged;

        /// <summary>CyberNet: before and after every fight frame. For everything that has to happen once per fight frame, not once per drawn frame.</summary>
        public static event Action BeforeFrame, AfterFrame;

        public Stopwatch updateWatch = new Stopwatch();

        public bool IsRunning { get; private set; }

        public IGameRunner Runner { get; private set; }

        public void DisconnectPlayer(int player)
        {
            if (Runner != null)
            {
                Runner.DisconnectPlayer(player);
            }
        }

        public void Shutdown()
        {
            if (Runner != null)
            {
                Runner.Shutdown();
                Runner = null;
            }
        }

        private void OnDestroy()
        {
            Shutdown();
            _instance = null;
        }

        protected virtual void OnPreRunFrame()
        {
        }

        private void Update()
        {
            if (IsRunning != (Runner != null))
            {
                IsRunning = Runner != null;
                OnRunningChanged?.Invoke(IsRunning);
                if (IsRunning)
                {
                    OnInit?.Invoke();
                }
            }
            if (IsRunning)
            {
                updateWatch.Start();
                RunFrames();
                updateWatch.Stop();

                OnStatus?.Invoke(Runner.GetStatus(updateWatch));
            }
        }

        /// <summary>
        /// CyberNet: runs as many fight frames as the time since the last drawn frame is worth, so that the fight has the
        /// same speed on every computer. (It used to run exactly one per drawn frame: in slow motion at 40 fps, and more
        /// than twice as fast on a 144 Hz screen.)
        /// </summary>
        private void RunFrames()
        {
            if (Input.anyKeyDown)
                NetworkInput.SKIP_INPUT = true;
            if (Time.timeScale <= 0f)
                NetworkInput.ForgetPresses(); // paused: what is pressed now is meant for the menu
            int frames = FightClock.Main.Advance(Time.deltaTime);
            for (int i = 0; i < frames && Runner != null; i++)
            {
                BeforeFrame?.Invoke();
                OnPreRunFrame();
                Runner.RunFrame();
                NetworkInput.SKIP_INPUT = false;
                AfterFrame?.Invoke();
            }
            if (frames > 0)
                OnStateChanged?.Invoke();
        }

        public void StartGame(IGameRunner runner)
        {
            Runner = runner;
            FightClock.Main.Reset();
        }

        public abstract void StartLocalGame();

    }
}