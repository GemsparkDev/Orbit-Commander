using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using OrbitCommander.Components;
using OrbitCommander.Entities;
using OrbitCommander.Particles;
using OrbitCommander.Story;
using System;
using System.Collections.Generic;
using UILib.Content;

namespace OrbitCommander.Core;
public static class CurrentGameState
{
    private static GameState currentGameState = new FadeIn();
    public static void SwitchState(GameState _gameState)
    {
        Engine.VirtualUI.DisableAll();
        UI.TerminalScreen.IsEnabled = true;
        SoundManager.SetAllSounds(false);
        if(!_gameState.PersistentParticles)
        {
            ParticleManager.Initialize();
        }
        currentGameState = _gameState;
        currentGameState.Initialize();
    }
    public static void Update()
    {
        currentGameState.Update();
    }
    public static void Draw(SpriteBatch _spriteBatch)
    {
        currentGameState.Draw(_spriteBatch);
    }
}
public abstract class GameState
{
    public virtual bool PersistentParticles => false;
    public virtual void Initialize() { }
    public abstract void Update();
    public abstract void Draw(SpriteBatch _spriteBatch);
    //Useful if several game states want to render the same game space
    protected static void RenderGamespace(SpriteBatch _spriteBatch)
    {
        //Disables rendering when disabled
        if (Engine.SaveGame != null && !Engine.SaveGame.Player.IsEnabled)
        {
            _spriteBatch.Draw(Assets.Get(Sprites.DeadFile), Engine.Camera.Position, null, Color.White, 0, Assets.DimsOf(Sprites.DeadFile) / 2, UIManager.UIScale, 0, 0);
            return;
        }
        Engine.SaveGame.CurrentMission.Draw(_spriteBatch);
        ParticleManager.Draw(_spriteBatch);
        if (SaveGame.DebugMode)
        {
            Vector2 cameraPos = Engine.Camera.Position;
            Vector2 sz = Engine.BackBuffer / 2 / Engine.Camera.Zoom;
            for (int x = (int)Math.Ceiling((cameraPos.X - sz.X) / 50); x < (cameraPos.X + sz.X) / 50; x++)
            {
                Color col = x % 10 == 0 ? new Color(0.2f, 0.2f, 0.2f) : new Color(0.1f, 0.1f, 0.1f);
                _spriteBatch.Draw(Engine.Line, new Vector2(x * 50, cameraPos.Y - sz.Y), new Rectangle(x * 50, 0, 1, (int)(2 * sz.Y)), col, 0, Vector2.Zero, 1, 0, 0);
            }
            for (int y = (int)Math.Ceiling((cameraPos.Y - sz.Y) / 50); y < (cameraPos.Y + sz.Y) / 50; y++)
            {
                Color col = y % 10 == 0 ? new Color(0.2f, 0.2f, 0.2f) : new Color(0.1f, 0.1f, 0.1f);
                _spriteBatch.Draw(Engine.Line, new Vector2(cameraPos.X - sz.X, y * 50), new Rectangle(0, y * 50, (int)(2 * sz.X), 1), col, 0, Vector2.Zero, 1, 0, 0);
                if (y % 10 == 0)
                {
                    for (int x = (int)Math.Ceiling((cameraPos.X - sz.X) / 500) * 10; x < (cameraPos.X + sz.X) / 50; x += 10)
                    {
                        var text = $"{x},{y}";
                        _spriteBatch.DrawString(Assets.Rasterforge, text, new Vector2(x * 50, y * 50), Color.White, 0, Assets.Rasterforge.MeasureString(text) / 2, 1, 0, 0);
                    }
                }
            }
        }
    }
}
public class FadeIn : GameState
{
    private float time = 0;
    private float transparencyTime = 0;
    bool canContinue = false;
    public override void Draw(SpriteBatch _spriteBatch)
    {
        float t2 = 1 - transparencyTime;
        if (time < 9)
        {
            float val = time / 2 - time * time / 18;
            float transparency = Math.Clamp(val, 0, 1) * t2;
            _spriteBatch.Draw(Assets.Get(Sprites.Title), Vector2.Zero, null, Color.White * transparency, 0, Assets.DimsOf(Sprites.Title) / 2, UIManager.UIScale, 0, 0);
        }
        else if (time > 11)
        {
            float transparency = Math.Min((time - 11) / 3, 1) * t2;
            string s = $"Press E to continue.";
            _spriteBatch.DrawString(Assets.Ithica, s, -Assets.Ithica.MeasureString(s) / 2, Color.White * transparency);
        }
    }

    public override void Update()
    {
        if(time < 14)
        {
            time += Engine.DeltaSeconds * 1.5f;
        }
        if(canContinue)
        {
            transparencyTime += Engine.DeltaSeconds;
        }    
        if(transparencyTime > 1)
        {
            Engine.Cursor = new Cursor(Engine.BackBuffer / 2);
            CurrentGameState.SwitchState(new MainMenu());
            UI.SingleplayerButton.OnRisingInteract(Vector2.Zero);
        }
        if(Input.SwapPrimary.IsDown)
        {
            canContinue = true;
        }
    }
    public override void Initialize()
    {
        UI.TerminalMenu.IsEnabled = false;
        UI.TacticalMenu.IsEnabled = false;
        base.Initialize();
    }
}
public class MainMenu : GameState
{
    public override void Initialize()
    {
        UI.GameplayGlobals.IsEnabled = false;
        UI.MainGlobals.IsEnabled = true;
        SoundManager.ChangeTrack(Assets.Get(Sound.menu));
        UI.TerminalMenu.IsEnabled = true;
        UI.TacticalMenu.IsEnabled = true;
        UI.TerminalMenu.CurrentTab = 0;
        UI.TerminalScreen.CurrentTab = 0;
        Engine.Camera.Position = Vector2.Zero;
        Engine.Camera.Zoom = 1;
    }
    public override void Update() { }
    public override void Draw(SpriteBatch _spriteBatch) { }
}
public class PlayingGame : GameState
{
    public override bool PersistentParticles => true;
    public override void Initialize()
    {
        UI.GameplayGlobals.IsEnabled = true;
        UI.TerminalMenu.CurrentTab = 1;
        UI.TerminalScreen.CurrentTab = 1;
        if (Engine.SaveGame.Player.dockedEntity != null && Engine.SaveGame.Player.dockedEntity.Menu != null)
        {
            Engine.SaveGame.Player.dockedEntity.Menu.IsEnabled = true;
        }
    }
    public override void Update()
    {
        Engine.SaveGame.CurrentMission.Update();
        Engine.SaveGame.Player.RestrictedActions();
        Engine.DialogueManager.Update();
        ParticleManager.Update();
        if (!Input.Exit.WasDown && Input.Exit.IsDown)
        {
            SoundManager.SetAllSounds(false);
            CurrentGameState.SwitchState(new PausedGame());
        }
        if (!Engine.Self.IsActive)
        {
            CurrentGameState.SwitchState(new PausedGame());
        }
    }
    public override void Draw(SpriteBatch _spriteBatch)
    {
        RenderGamespace(_spriteBatch);
    }
}
public class PausedGame : GameState
{
    public override bool PersistentParticles => true;
    public override void Update()
    {
        if (!Input.Exit.WasDown && Input.Exit.IsDown)
        {
            CurrentGameState.SwitchState(new PlayingGame());
        }
    }
    public override void Initialize()
    {
        UI.TerminalMenu.CurrentTab = 0;
        UI.TerminalScreen.CurrentTab = 0;
        UI.PauseMenu.IsEnabled = true;
        UI.GameplayGlobals.IsEnabled = true;
    }
    public override void Draw(SpriteBatch _spriteBatch)
    {
        RenderGamespace(_spriteBatch);
    }
}
public class MissionSelect : GameState
{
    private float time = Util.Random.NextSingle() * 1000f;
    private Vector2 playerPosition;
    private List<(int system, ParticleEmitter orbit)> missionOrbits = [];
    private ParticleEmitter sun = new(Assets.Get(Sprites.Dot), new Vector2(Engine.BackBuffer.X / 6, 0), 20, new Color(255, 255, 0));
    public MissionSelect()
    {
        var center = new Vector2(Engine.BackBuffer.X / 6, 0);
        foreach (var data in Mission.missions)
        {
            var orbit = (data.data.System, new ParticleEmitter(Assets.Get(Sprites.Dot), center, data.data.OrbitDistance, new Color(0, 255, 255)));
            missionOrbits.Add(orbit);
        }
        var playerMission = Mission.missions[Engine.SaveGame.CurrentMissionIndex].data;
        if (playerMission.OrbitDistance > 0)
        {
            float freq = MathF.Sqrt(playerMission.OrbitDistance * playerMission.OrbitDistance * playerMission.OrbitDistance) / 100;
            playerPosition = new Vector2(Engine.BackBuffer.X / 6, 0) + new Vector2(MathF.Cos(time / freq), MathF.Sin(time / freq)) * playerMission.OrbitDistance;
        }
        else
        {
            playerPosition = new Vector2(Engine.BackBuffer.X / 6, 0);
        }
        if(Engine.SaveGame.Player.IsCapsule)
        {
            Engine.SaveGame.Player.IsCapsule = false;
            Engine.SaveGame.Player.Texture = Assets.Get(Sprites.Player);
        }
    }
    public static MissionSelect New() => new MissionSelect();
    public override void Initialize()
    {
        ParticleManager.Initialize();
        Events.UpdateModulesUI();
        Events.UpdateMissionText();
        Events.UpdateInventoryUI();
        Engine.DialogueManager.Clear();
        Engine.Camera.Position = Vector2.Zero;
        Engine.Camera.Zoom = 1;

        SoundManager.PlayGlobalSound(Assets.Get(Sound.Interact));
        SoundManager.ChangeTrack(Assets.Get(Sound.menu));
        UI.MissionSelect.IsEnabled = true;
        if(Engine.SaveGame.StolenModule != null)
        {
            UI.StolenModule.Texture = Engine.SaveGame.StolenModule.Texture;
            UI.ModuleText.Text = "Stolen Module: " + Engine.SaveGame.StolenModule.Name;
        }
        else
        {
            UI.StolenModule.Texture = null;
            UI.ModuleText.Text = "";
        }
    }
    public override void Update()
    {
        for (int i = 0; i < Engine.SaveGame.QueuedItems.Count; i++)
        {
            if (Engine.SaveGame.QueuedItems[i].IsExpired)
            {
                Engine.SaveGame.QueuedItems.RemoveAt(i);
            }
        }
        time += Engine.DeltaSeconds;
        ParticleManager.Update();
        var pos = Engine.Cursor.CursorPosition;
        float distance = Vector2.Distance(pos, new Vector2(Engine.BackBuffer.X * 2 / 3, Engine.BackBuffer.Y / 2));
        for (int i = 0; i < Mission.missions.Count; i++)
        {
            var mission = Mission.missions[i].data;
            if (mission.OrbitDistance > 0)
            {
                float freq = MathF.Sqrt(mission.OrbitDistance * mission.OrbitDistance * mission.OrbitDistance) / 100;
                pos = new Vector2(Engine.BackBuffer.X / 6, 0) + new Vector2(MathF.Cos(time / freq), MathF.Sin(time / freq)) * mission.OrbitDistance;
            }
            else
            {
                pos = new Vector2(Engine.BackBuffer.X / 6, 0);
            }
            if (i == Engine.SaveGame.CurrentMissionIndex)
            {
                playerPosition = playerPosition * 0.95f + pos * 0.05f;
            }
            if (mission.System != Engine.SaveGame.System)
            {
                continue;
            }
            var color = new Color(0, 255, 255);
            if (Engine.SaveGame.FleetSystem > mission.System)
            {
                color = new Color(255, 127, 0);
            }
            bool canSelect = true;
            if (Engine.SaveGame.CompletedMissions[i])
            {
                if (Engine.SaveGame.FleetSystem > mission.System)
                {
                    color = new Color(255, 255, 0);
                }
                else
                {
                    color = new Color(0, 255, 0);
                }
            }
            foreach (var prerequisite in mission.Prerequisites)
            {
                if (!Engine.SaveGame.CompletedMissions[prerequisite])
                {
                    color = new Color(0, 100, 100);
                    canSelect = false;
                }
            }
            if (canSelect && Math.Abs(mission.OrbitDistance - distance) < 10)
            {
                color = Color.White;
                if (!Input.LMB.IsDown && Input.LMB.WasDown)
                {
                    Engine.SaveGame.SetMission(i);
                }
            }

            missionOrbits[i].orbit.particleColor = color;
            var orbit = missionOrbits[i];
            if (orbit.system == Engine.SaveGame.System && !(mission.OrbitDistance <= 0 && !canSelect))
            {
                ParticleManager.Add(new Particle(Assets.Get(Sprites.Circle), pos, 0, color));
                orbit.orbit.Update();
            }
        }
        sun.Update();
    }
    public override void Draw(SpriteBatch _spriteBatch)
    {
        ParticleManager.Draw(_spriteBatch);
        if (Engine.SaveGame.CurrentMissionIndex >= Mission.missions.Count)
        {
            Engine.SaveGame.PrevMission();
        }
        if (Engine.SaveGame.System == Mission.missions[Engine.SaveGame.CurrentMissionIndex].data.System)
        {
            _spriteBatch.Draw(Assets.Get(Sprites.Miniplayer), playerPosition, null, new Color(0, 255, 0), 0, Vector2.Zero, 1, 0, 0);
        }
        for (int i = 0; i < Engine.SaveGame.QueuedItems.Count; i++)
        {
            var item = Engine.SaveGame.QueuedItems[i];
            var texture = item.Texture;
            var pos = (new Vector2(20, 20) + new Vector2(30, 0) * i) * UIManager.UIScale - Engine.BackBuffer / 2;
            _spriteBatch.Draw(texture, pos, null, Color.White, 0, new Vector2(texture.Width, texture.Height) / 2, UIManager.UIScale, 0, 0);
            for (float j = 0; j <= MathF.Tau * (item.Cost / (float)item.MaxCost) + float.Epsilon; j += MathF.Tau / (3 * UIManager.UIScale * UIManager.UIScale))
            {
                _spriteBatch.Draw(Assets.Get(Sprites.Dot), Util.ToUnitVector(j) * texture.Height / 1.5f * UIManager.UIScale + pos, null, Color.White, j, Assets.DimsOf(Sprites.Dot) / 2, UIManager.UIScale, 0, 0);
            }
        }
    }
}
public class Victory : GameState
{
    public override void Initialize()
    {
        Engine.Camera.Position = Vector2.Zero;
        Engine.Camera.Zoom = 1;
    }
    public override void Update() { }
    public override void Draw(SpriteBatch _spriteBatch)
    {
        _spriteBatch.DrawString(Assets.Rasterforge, "You Win!", new Vector2(-12 * 8, -60) * UIManager.UIScale + Engine.Camera.Position, Color.Yellow, 0, Vector2.Zero, UIManager.UIScale * 2, SpriteEffects.None, 0);
        _spriteBatch.DrawString(Assets.Rasterforge, $"Your Time: {Engine.IngameTime.DrawText}", new Vector2(-12 * 12 / 2, 12 * 4 - 60) * UIManager.UIScale + Engine.Camera.Position, Color.White, 0, Vector2.Zero, UIManager.UIScale / 2, SpriteEffects.None, 0);
    }
}
public class Cutscene(List<IEvent> _events, List<IActor> _actors, GameState _nextGameState) : GameState
{
    private float time = 0;
    private float escapeTime = 0;
    public bool IsPaused { get; set; } = false;
    public override void Initialize()
    {
        time = 0;
        Engine.Camera.Position = Vector2.Zero;
        Engine.Camera.Zoom = 1;
    }
    public override void Update()
    {
        if (Input.Exit.IsDown)
        {
            if (escapeTime < 1)
            {
                escapeTime += Engine.DeltaSeconds;
            }
            else
            {
                time = 99999;
            }
        }
        else if (escapeTime > 0)
        {
            escapeTime -= Engine.DeltaSeconds;
        }
        ParticleManager.Update();
        Engine.DialogueManager.Update();
        if (!IsPaused)
        {
            time += Engine.DeltaSeconds;
        }
        bool isActive = false;
        foreach (var _event in _events)
        {
            //Checks every event to see if they are complete
            //If every event is no longer active, so too is the cutscene
            isActive = _event.Update(time) || isActive;
        }
        if (!isActive)
        {
            CurrentGameState.SwitchState(_nextGameState);
        }
    }
    public override void Draw(SpriteBatch _spriteBatch)
    {
        ParticleManager.Draw(_spriteBatch);
        foreach (var actor in _actors)
        {
            actor.Draw(_spriteBatch);
        }
        _spriteBatch.DrawString(Assets.Rasterforge, $"{Input.Exit.InputString} to skip", Engine.Camera.Position + Engine.BackBuffer / 2 - Assets.Rasterforge.MeasureString($"{Input.Exit.InputString} to skip") / 2 - new Vector2(100, 100), Color.White * (0.5f + escapeTime * 0.5f));
    }
}
public class Loading(Action _function, LoadingStage _stage) : GameState
{
    public override void Draw(SpriteBatch _spriteBatch)
    {
        _spriteBatch.DrawString(Assets.Rasterforge, "Loading...", Vector2.Zero, Color.White, 0, Assets.Rasterforge.MeasureString("Loading...")/2, 4, 0, 0);
    }
    public override void Update()
    {
        if(_stage <= Engine.Self.LoadingStage)
        {
            _function();
        }
    }
}

