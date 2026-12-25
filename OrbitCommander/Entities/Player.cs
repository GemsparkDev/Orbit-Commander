using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using OrbitCommander.Components;
using OrbitCommander.MissionComponents;
using OrbitCommander.Particles;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using UILib.Content;
using OrbitCommander.Core;

namespace OrbitCommander.Entities;

public class Player : Entity
{
    //Serialized variables
    private int spareFuses = 1;
    private bool aimAssist = true;
    private bool[] powerFuses = [ true, true, true, true, true, false, false, false, false, false ];
    private int[] modulePower = [
        2, 2, 2, 2, 2
    ];
    public Module Hull { get => modules[ModuleType.Hull]; set => modules[ModuleType.Hull] = value; }
    public Weapon Gun { get => modules[ModuleType.Guns] as Weapon; set => modules[ModuleType.Guns] = value; }
    public Module Engines { get => modules[ModuleType.Engines]; set => modules[ModuleType.Engines] = value; }
    public Module Sensors { get => modules[ModuleType.Sensors]; set => modules[ModuleType.Sensors] = value; }
    public Module Core { get => modules[ModuleType.Core]; set => modules[ModuleType.Core] = value; }
    public Weapon SecondaryWeapon { get; set; } = null;
    public readonly Dictionary<ModuleType, Module> modules = new()
    {
        { ModuleType.Hull, ItemFactory.Retrieve(0) },
        { ModuleType.Guns, ItemFactory.Retrieve(1) },
        { ModuleType.Engines, ItemFactory.Retrieve(2) },
        { ModuleType.Sensors, ItemFactory.Retrieve(3) },
        { ModuleType.Core, ItemFactory.Retrieve(4) }
    };

    public bool IsCapsule { get; set; } = false;
    public Dockable dockedEntity;
    public List<Pickup> leashedMaterials = [];
    private ParticleEmitter smokeParticles = new(Assets.Get(Sprites.Circle), 1f, Vector2.Zero, 0, MathF.PI / 4, 1, 0.5f, Color.Gray, EmitterType.EmissionOverTime) { isEmitterActive = false, particleFadeToColor = new Color(169, 169, 169, 0) };
    private float swapCd, cachedDamageCd, deathCd = 0;
    public float invincibilityCd, restartCd = 0;
    public int cachedDamage = 0;
    public Vector2 FireDirection { get; private set; }
    private SoundEffectInstance engineSounds;
    //IsEnabled manages dead file sprite
    public bool IsEnabled { get; private set; } = true;
    public bool CanBeReenabled { get; set; } = false;
    public bool IsDocked => dockedEntity != null;
    public bool isEngineActive = false;
    public bool canGatherResources = false;
    private bool isSensorActive = true;
    public SensorType sensorType = SensorType.Basic;
    private float sensorCD = 0;
    public Vector2 EngineDirection { get; private set; }
    private Vector2 startLocation = Vector2.Zero;
    public int Progression { get; set; } = 3;
    public override int SensingAbility
    {
        get
        {
            if (Sensors == null)
            {
                return -1;
            }
            int sensing = 1 + Statuses.SensingChange;
            foreach(var module in modules)
            {
                sensing += module.Value.SensingChange();
            }
            float x = (float)CountFuses(ModuleType.Sensors) - 2;
            //Fuse modifiers: 0 = -2, 1 = -1, 2 or 3 = 0, 4 = +1
            return sensing + (int)Math.Floor(x * x * x / 5);
        }
    }
    public override int StealthAbility
    {
        get
        {
            if (RevealDuration > 0)
            {
                return -99;
            }
            int stealth = Statuses.StealthChange;
            foreach (var module in modules)
            {
                stealth += module.Value.StealthChange();
            }
            if (isEngineActive)
            {
                stealth -= 1;
            }
            return stealth;
        }
    }
    public override int Health { get => modules.Select(x => x.Value.Health).Sum(); set => throw new InvalidOperationException(); }
    public override int MaxHealth { get => modules.Select(x => x.Value.MaxHealth).Sum(); set => throw new InvalidOperationException(); }
    public Player(Vector2 _position, Vector2 _velocity, float _angle)
        : base(_position, _velocity, _angle, 0)
    {
        AddComponent(new Stealth(this));
        AddComponent(new Temp());
        AddComponent(new Statuses(this));
        AddComponent(new Friendly(this) { Team = Team.Friendly });
        AddComponent(new Sprite(this, SaveGame.ColorScheme.TeamColors[Team]) { Texture = Assets.Get(Sprites.Player) });
        engineSounds = Assets.Get(Sound.FireEngines).CreateInstance();
        engineSounds.IsLooped = true;
        var textures = new Texture2D[modules.Count];
        for (int i = 0; i < modules.Count; i++)
        {
            textures[i] = (modules[(ModuleType)i] as IData).Texture;
        }
        AddComponent(new Collide(this, PlayerCollide));
        AddTag(Tags.IsImportant);
        Events.SetFuseModuleDecals(textures);
        Events.UpdateFuseUI(modulePower, powerFuses, spareFuses, this);
    }
    /*
    public Player(string _serialization, LoadLogger _logger)
        : base(Vector2.One, Vector2.One, 0, 0)
    {
        var serialization = SaveGame.Disassemble(_serialization);
        AddComponent(new Stealth(this));
        AddComponent(new Temp());
        AddComponent(new Statuses(this));
        AddComponent(new Friendly(this) { Team = Team.Friendly });
        AddComponent(new Sprite(this, SaveGame.ColorScheme.TeamColors[Team]) { Texture = Assets.Get(Sprites.Player) });
        engineSounds = Assets.Get(Sound.FireEngines).CreateInstance();
        engineSounds.IsLooped = true;
        AddComponent(new Collide(this, PlayerCollide));
        if(Int32.TryParse(serialization[0], out int _fuses))
        {
            spareFuses = _fuses;
        }
        if(bool.TryParse(serialization[1], out bool _assist))
        {
            aimAssist = _assist;
        }
        var fuses = SaveGame.Disassemble(serialization[2]);
        for(int i = 0; i < 5; i++)
        {
            for(int j = 0; j < 4; j++)
            {
                if(bool.TryParse(fuses[i * 4 + j], out bool _result))
                {
                    moduleFuses[i, j] = _result;
                }
                else
                {
                    throw new ArgumentException("Player loading failed: Invalid fuses");
                }
            }
        }
        for(ModuleType i = ModuleType.Hull; i <= ModuleType.Core; i++)
        {
            modules[i] = (Module)ItemFactory.TryDeserialize(serialization[(int)i + 3], _logger);
        }
        SecondaryWeapon = (Weapon)ItemFactory.TryDeserialize(serialization[8], _logger);
        var textures = new Texture2D[modules.Count];
        for (int i = 0; i < modules.Count; i++)
        {
            textures[i] = (modules[(ModuleType)i] as IData).Texture;
        }
        Events.SetFuseModuleDecals(textures);
        Events.UpdateFuseUI(moduleFuses, spareFuses);
    }
    */
    public override void Update()
    {
        GetComponent<Sprite>().TargetColor = SaveGame.ColorScheme.TeamColors[Team];
        if(Core.Health <= 0 && !IsCapsule)
        {
            SoundManager.PlayGlobalSound(Assets.Get(Sound.Death));
            Util.Explode(Position, Velocity, 50, 100);
            ParticleManager.Add(new Particle(Assets.Get(Sprites.Explosion), 5, Position, Vector2.Zero, 0, 0, Color.White, Color.Transparent));
            Engine.ShakeScreen(1);
            IsCapsule = true;
            deathCd = 60; //60 seconds is ideal for the player to grab whatever they can.
            for(ModuleType i = ModuleType.Hull; i <= ModuleType.Core; i++)
            {
                var module = modules[i];
                if (module.Type is not Modules.EmptyModule and not Modules.EmergencyEngine and not Modules.PointDefense)
                {
                    module.Position = Position;
                    module.Velocity = Velocity + new Vector2(Util.OneToNegOne(), Util.OneToNegOne()) * 20;
                    module.AngularVelocity = Util.OneToNegOne() / 6;
                    module.isFailed = true;
                    module.Health = 1;
                    Engine.SaveGame.CurrentMission.Add(module);
                }
                if(i == ModuleType.Engines)
                {
                    modules[i] = new EmergencyEngine();
                }
                else if(i == ModuleType.Guns)
                {
                    modules[i] = new PointDefense();
                }
                else
                {
                    modules[i] = new EmptyModule();
                }
            }
            if(SecondaryWeapon != null)
            {
                SecondaryWeapon.Position = Position;
                SecondaryWeapon.Velocity = Velocity + new Vector2(Util.OneToNegOne(), Util.OneToNegOne()) * 20;
                SecondaryWeapon.AngularVelocity = Util.OneToNegOne() / 6;
                SecondaryWeapon.isFailed = true;
                SecondaryWeapon.Health = 1;
                Engine.SaveGame.CurrentMission.Add(SecondaryWeapon);
                SecondaryWeapon = null;
            }
            GetComponent<Sprite>().Texture = Assets.Get(Sprites.PlayerCapsule);
            cachedDamage = 0;
            cachedDamageCd = 0;

            Events.UpdateModulesUI();
            Engine.SaveGame.CurrentMission.FailMission();
        }
        leashedMaterials = [.. leashedMaterials.Where(x => !x.isExpired)];
        if(restartCd <= 0 && Events.AcknowledgeMessage(Message.RestartModules) && modules.Any(x => x.Value.isFailed))
        {
            restartCd = 1.5f;
        }
        else if(restartCd > 0)
        {
            restartCd -= Engine.DeltaSeconds;
            if(restartCd <= 0)
            {
                var module = modules.Values.Last(x => x.isFailed);
                module.isFailed = false;
                //Small bonus to module health to keep players alive in firefights
                module.Health = Math.Min(module.MaxHealth, module.Health + Util.Random.Next(1, 4));
                if (modules.Any(x => x.Value.isFailed))
                {
                    restartCd = 1.5f;
                    SoundManager.PlaySound(Assets.Get(Sound.Interact), Position);
                }
                else
                {
                    SoundManager.PlaySound(Assets.Get(Sound.Full), Position);
                }
            }
        }
        if (invincibilityCd > 0)
        {
            invincibilityCd -= Engine.DeltaSeconds;
        }
        if(swapCd > 0)
        {
            swapCd -= Engine.DeltaSeconds;
            if(swapCd <= 0)
            {
                SoundManager.PlayGlobalSound(Assets.Get(Sound.Click));
                (Gun, SecondaryWeapon) = (SecondaryWeapon, Gun);
                Events.UpdateModulesUI();
                swapCd = 0;
            }
        }
        if(deathCd > 0 && IsCapsule)
        {
            deathCd -= Engine.DeltaSeconds;
            if(deathCd <= 0)
            {
                Engine.SaveGame.MissionResults(Engine.SaveGame.CurrentMission.Wave, [.. Engine.SaveGame.CurrentMission.Entities.OfType<Module>()]);
                CurrentGameState.SwitchState(new MissionSelect());
            }
        }
        if(cachedDamageCd > 0)
        {
            cachedDamageCd -= Engine.DeltaSeconds;
        }
        else if(cachedDamage > 0)
        {
            var _randomType = (ModuleType)Util.Random.Next(1, 4);
            if (modules[ModuleType.Hull].Health > 0)
            {
                DecreaseModuleHealth(ModuleType.Hull);
            }
            else if (modules[_randomType].Health > 0)
            {
                DecreaseModuleHealth(_randomType);
            }
            else
            {
                DecreaseModuleHealth(ModuleType.Core);
            }
            void DecreaseModuleHealth(ModuleType _type)
            {
                //Higher true fuse count results in modules sometimes taking more damage
                //Fuses vs damage: 0 -> 50%, 1 -> 75%, 2 -> 100%, 3 -> 100%, 4 -> 108%
                //Bonus fuses shouldn't increase damage (for balancing reasons)
                int i = (int)_type;
                float ratio = MathF.Sqrt(modulePower[i] / 2) / 2 + 0.5f;
                int truncate = (int)Math.Truncate(ratio);
                int damage = truncate + ((Util.Random.NextSingle() < (ratio - truncate)) ? 1 : 0);
                modules[_type].Health = Math.Max(modules[_type].Health - damage, 0);
            }
            cachedDamage--;
            cachedDamageCd = 20 / (float)(cachedDamage + 10);
            //Guaranteed death sped along
            if (cachedDamage > 100)
            {
                cachedDamageCd *= 0.1f;
            }
        }

        float currentHealth = modules.Values.Sum(x => x.Health);
        float maxHealth = modules.Values.Sum(x => x.MaxHealth);
        for(int i = 0; i < modules.Count; i++)
        {
            UI.HealthSliders[i].SetInterval(modules[(ModuleType)i].Health, modules[(ModuleType)i].MaxHealth);
        }
        if (Gun.CritCondition)
        {
            UI.ModuleSliders[(int)ModuleType.Guns].Colors[0] = Color.White;
            UI.ModuleSliders[(int)ModuleType.Guns].Colors[1] = Color.DarkGray;
        }
        else
        {
            UI.ModuleSliders[(int)ModuleType.Guns].Colors[0] = Color.Yellow;
            UI.ModuleSliders[(int)ModuleType.Guns].Colors[1] = Color.Gray;
        }

        float lerp = (MathF.Sin(Engine.Time) + 1f) / 2;
        Vector3 colorVec = new Vector3(1, 0, 0) * lerp + new Vector3(1, 0.2f, 0.2f) * (1f - lerp);

        //Only displays if the player has abilities unlocked
        if (Progression > 1 || SaveGame.DebugMode)
        {
            colorVec = new Vector3(0, 1, 1) * lerp + new Vector3(0.2f, 1, 0.8f) * (1f - lerp);
            UI.ModuleSliders[(int)ModuleType.Core].Colors[0] = new Color(colorVec.X, colorVec.Y, colorVec.Z);
            UI.ModuleSliders[(int)ModuleType.Core].Colors[1] = Color.DarkGray;
        }
        else
        {
            UI.ModuleSliders[(int)ModuleType.Core].Colors[0] = Color.Transparent;
            UI.ModuleSliders[(int)ModuleType.Core].Colors[1] = Color.Transparent;
        }
        var temp = Temperature;
        if(temp > 0)
        {
            UI.Thermometer.Colors[1] = Color.Orange * temp;
            UI.Thermometer.SetInterval(0.5f, 1, 0);
            UI.Thermometer.SetInterval(temp/2 + 0.5f, 1, 1);
        }
        else
        {
            UI.Thermometer.Colors[1] = Color.Cyan * -temp;
            UI.Thermometer.SetInterval((1+temp)/2, 1, 0);
            UI.Thermometer.SetInterval(0.5f, 1, 1);
        }
        LowerCooldown();
        if (currentHealth > maxHealth / 2)
        {
            smokeParticles.isEmitterActive = false;
        }
        else
        {
            smokeParticles.isEmitterActive = true;
            smokeParticles.speedOfEmission = 25f - currentHealth / 4;
        }
        base.Update();
        if (dockedEntity != null)
        {
            if (IsDocked && !dockedEntity.Entity.isExpired)
            {
                Position = dockedEntity.Entity.GetComponent<Transform>().Position;
                Velocity = dockedEntity.Entity.GetComponent<Transform>().Velocity;
            }
            else
            {
                dockedEntity = null;
            }
        }

        if (Progression < 0)
        {
            isEngineActive = false;
        }
        //Ensures that target vector performs identically in all resolutions
        //Testing
        //ParticleManager.Add(new Particle(Assets.Get(Sprite.Circle), mouseCamPos, 0, Color.White));
        //ParticleManager.Add(new Particle(Assets.Get(Sprite.Circle), position, 0, Color.White));
        if(UI.IsMap)
        {
            FireDirection = Vector2.Normalize((Engine.Cursor.CursorPosition - Engine.BackBuffer / 2) / Engine.Camera.Zoom - Position);
        }
        else
        {
            Vector2 mouseCamPos = Engine.Camera.Position + (Engine.Cursor.CursorPosition - Engine.BackBuffer / 2) / Engine.Camera.Zoom;
            FireDirection = Vector2.Normalize(mouseCamPos - Position);
        }
        AngularVelocity = 0;

        Engine.Camera.Rotation = Engine.ScreenShakeFactor * Engine.ScreenShakeFactor * (Util.Random.NextSingle() - 0.5f) * 0.15f;
        //If the player is further from the camera, put more weight on the player
        //Tanh prevents frac from going above 1
        if(UI.IsMap)
        {
            Engine.Camera.Position = Engine.Camera.Position * 0.8f + Engine.ScreenShakeFactor * Engine.ScreenShakeFactor * new Vector2(Util.Random.NextSingle() - 0.5f, Util.Random.NextSingle() - 0.5f) * 50;
            Engine.Camera.Zoom = Engine.Camera.Zoom * 0.8f + 0.05f;
        }
        else
        {
            float frac = MathF.Tanh(Vector2.Distance(Position, Engine.Camera.Position) / 750);
            var planet = (Engine.SaveGame.CurrentMission.Entities.Where(x => x is Planet).ToArray());
            float sum = 0.75f;
            foreach (var p in planet)
            {
                sum += p.ColliderRadius / (Vector2.Distance(p.Position, Position));
            }
            Engine.Camera.Zoom = Engine.Camera.Zoom * 0.8f + sum * 0.2f;
            Engine.Camera.Position = Position * frac + Engine.Camera.Position * (1 - frac) + Engine.Cursor.CursorPosition / 16 - Engine.BackBuffer / 32
            + Engine.ScreenShakeFactor * Engine.ScreenShakeFactor * new Vector2(Util.Random.NextSingle() - 0.5f, Util.Random.NextSingle() - 0.5f) * 50;
        }
        if (!IsDocked && Progression > -1)
        {
            Engine.SaveGame.CurrentMission.CalculateTrajectory(Position, Velocity, ColliderRadius);
            Engine.SaveGame.CurrentMission.CalculateTrajectory(Position, IdealSpeedWithVelocity(Player.Gun.Speed), 8 * SaveGame.EnemyHitboxModifier, 1);
        }
        var pickups = Engine.SaveGame.CurrentMission.Entities.Where(x => x is Pickup);
        foreach (var pickup in pickups)
        {
            int index = leashedMaterials.IndexOf(pickup as Pickup);
            if (index == -1)
            {
                if (leashedMaterials.Count < 3 && canGatherResources && IsFriendly(pickup) && Vector2.DistanceSquared(pickup.Position, Position) < 1375)
                {
                    leashedMaterials.Add(pickup as Pickup);
                    if (leashedMaterials.Count < 3)
                    {
                        SoundManager.PlaySound(Assets.Get(Sound.Interact), Position);
                    }
                    else
                    {
                        SoundManager.PlaySound(Assets.Get(Sound.Full), Position);
                    }
                }
                pickup.Velocity *= 1 - Engine.DeltaSeconds * 2;
            }
            else
            {
                Entity parent;
                if (index == 0)
                {
                    parent = this;
                }
                else
                {
                    parent = leashedMaterials[index - 1];
                }
                var relativePos = Vector2.Normalize(parent.Position - pickup.Position);
                pickup.Velocity += (parent.Position - relativePos * 20 - pickup.Position) * Engine.DeltaSeconds * 0.4f;
                float offset = Util.FIED(0.05f);
                pickup.Velocity = parent.Velocity * (1 - offset) + pickup.Velocity * offset;
            }
        }
    }
    public void SwapPrimary()
    {
        if (Progression > -1 && IsEnabled)
        {
            if (SecondaryWeapon != null)
            {
                swapCd = 0.5f;
            }
            else
            {
                SoundManager.PlayGlobalSound(Assets.Get(Sound.Fail));
            }
        }
    }
    public void ToggleAimAssist()
    {
        if (Progression > -1)
        {
            aimAssist = !aimAssist;
            SoundEffectInstance sound = Assets.Get(Sound.Click).CreateInstance();
            if (aimAssist)
            {
                sound.Pitch = 0.5f;
            }
            SoundManager.PlayGlobalSound(sound);
        }
    }
    public void Disable()
    {
        IsEnabled = false;
        SoundManager.PlayGlobalSound(Assets.Get(Sound.Undock));
        Events.UpdateModulesStatus(IsEnabled, modules.Select((m) => m.Value.isFailed));
    }
    public void Enable()
    {
        if(!CanBeReenabled)
        {
            return;
        }
        SoundManager.PlayGlobalSound(Assets.Get(Sound.Dock));
        CanBeReenabled = false;
        float sum = modulePower.Sum();
        float max = 0;
        foreach(var fuse in powerFuses)
        {
            if(fuse)
            {
                max += 2;
            }
        }
        IsEnabled = max >= sum;
        Events.UpdateModulesStatus(IsEnabled, modules.Select((m) => m.Value.isFailed));
    }
    public void LowerCooldown()
    {
        SecondaryWeapon?.OnUpdate(0.25f);
        for (int i = 0; i < modules.Count; i++)
        {
            var module = modules[(ModuleType)i];
            float fuseRatio = GetFuseRatio((ModuleType)i);
            module.OnUpdate(fuseRatio);

            //Sensor subtype behavior
            //Probably won't add more
            if(i == (int)Modules.TargettingModifier)
            {
                if (isSensorActive)
                {
                    switch (sensorType)
                    {
                        case SensorType.Lidar:
                            if (sensorCD > 0)
                            {
                                sensorCD -= Engine.DeltaSeconds;
                            }
                            else
                            {
                                for (int j = 0; j < 3 * fuseRatio; j++)
                                {
                                    Vector2 dir = Util.ToUnitVector(Util.ToAngle(FireDirection) + Util.OneToNegOne() * Util.Random.NextSingle());
                                    var entity = Engine.SaveGame.CurrentMission.Hitscan(Position, dir, 2000, false, out Vector2 end, null, true);
                                    var vel = Vector2.Zero;
                                    var col = Color.White;
                                    if (entity.Count > 0)
                                    {
                                        vel = entity[0].Velocity;
                                        col = entity[0].Color;
                                        Vector3 color = new Vector3(col.R, col.G, col.B) / 255f;
                                        if (color != Vector3.Zero)
                                        {
                                            color.Normalize();
                                        }
                                        else
                                        {
                                            color = Vector3.One;
                                        }
                                        col = new Color(color.X, color.Y, color.Z, 1f);
                                    }
                                    ParticleManager.Add(new Particle(Assets.Get(Sprites.Dot), 1f, end, vel, 0, 0, col, Color.Transparent));
                                }
                            }
                            break;
                        case SensorType.Radar:
                            sensorCD += Engine.DeltaSeconds / fuseRatio;
                            if (sensorCD / fuseRatio > MathF.Tau)
                            {
                                sensorCD = 0;
                            }
                            if (sensorCD <= 0)
                            {
                                Vector2 dir = Util.ToUnitVector(sensorCD / fuseRatio);
                                var revealedEntities = Engine.SaveGame.CurrentMission.Hitscan(Position, dir, 2000, true, out Vector2 end, null).Where(x => x.HasComponent<Stealth>());
                                foreach (var entity in revealedEntities)
                                {
                                    entity.RevealDuration = 2f;
                                }
                                for (int j = 0; j < 12; j++)
                                {
                                    ParticleManager.Add(new Particle(Assets.Get(Sprites.Dot), Position + dir * 2 * (j + 4) + Velocity, 0, Color.Green * (1 - (float)j / 12)));
                                }
                                ParticleManager.Add(new Particle(Assets.Get(Sprites.Dot), end, 0, Color.White));
                            }
                            break;
                        case SensorType.PulseEmitter:
                            if (sensorCD > 0)
                            {
                                sensorCD -= Engine.DeltaSeconds;
                            }
                            else
                            {
                                foreach (var entity in Engine.SaveGame.CurrentMission.Entities)
                                {
                                    if (Vector2.Distance(entity.Position, Position) < 250 / fuseRatio && entity.HasComponent<Stealth>())
                                    {
                                        entity.RevealDuration += 0.5f;
                                    }
                                }
                                for (float angle = 0; angle < MathF.Tau; angle += MathF.PI / 60)
                                {
                                    ParticleManager.Add(new Particle(Assets.Get(Sprites.Dot), 1f, Position, Util.ToUnitVector(angle) * 2 / fuseRatio + Velocity, angle, 0, Color.Cyan, Color.Transparent));
                                }
                                sensorCD = 2 * fuseRatio;
                            }
                            break;
                    }
                }
            }
        }
    }
    public float GetFuseRatio(ModuleType _module)
    {
        //Square root of the ratio reduces impact with additional fuse (especially with weapon dps)
        return MathF.Sqrt((float)CountFuses(_module) / 2);
    }
    public void OnEnemyHit(Entity _entity, int _damage)
    {
        foreach(var module in modules)
        {
            module.Value.OnEnemyHit(_entity, _damage);
        }
    }
    public Entity Modify(Entity _projectile, float _crit, bool _condition)
    {
        _projectile.Temperature = Temperature;
        foreach (var module in modules)
        {
            module.Value.ModifyProjectile(_projectile);
        }
        if (_condition)
        {
            var attack = _projectile.GetComponent<Attack>();
            if (attack != null)
            {
                foreach (var module in modules)
                {
                    _crit = module.Value.ModifyCrit(_crit);
                }
                attack.Damage = (int)Math.Round(attack.Damage * _crit);
                attack.IsCrit = true;
            }
        }
        return _projectile;
    }
    public void Shoot(Entity _projectile, float _crit, bool _condition)
    {
        Engine.SaveGame.CurrentMission.Add(Modify(_projectile, _crit, _condition));
    }
    public void RestrictedActions()
    {
        if (SaveGame.DebugMode)
        {
            Vector2 mousePos = Engine.Cursor.CursorPosition + Engine.Camera.Position - Engine.BackBuffer / 2;
            mousePos = new Vector2(MathF.Round(mousePos.X / 25), MathF.Round(mousePos.Y / 25)) * 25;
            ParticleManager.Add(new Particle(Assets.Get(Sprites.Dot), mousePos, 0, Color.Red));
            if (startLocation != Vector2.Zero)
            {
                float f = 1;
                if (Input.ToggleAimAssist.IsDown)
                {
                    f = 0.5f;
                }
                float angle = MathF.Atan2(startLocation.Y - mousePos.Y, startLocation.X - mousePos.X) - MathF.PI / 2;
                Vector2 dir = Util.ToUnitVector(angle);
                for (float d = 0; d < (startLocation - mousePos).Length() / 4; d += 2)
                {
                    ParticleManager.Add(new Particle(Assets.Get(Sprites.Dot), startLocation + dir * d * 4, angle, Color.White * f));
                }
            }
            var comp = Engine.SaveGame.CurrentMission.GetComponent<Colliders>();
            if (Input.ModifyAbility.IsDown && comp.GetColliders.Length > 0)
            {
                Vector2 newPos = Engine.Cursor.CursorPosition + Engine.Camera.Position - Engine.BackBuffer / 2;
                Vector2 prevPos = Engine.Cursor.OldCursorPosition + Engine.Camera.Position - Engine.BackBuffer / 2;
                comp.GetColliders = [.. comp.GetColliders.Where(x => !x.IsColliding(prevPos, newPos - prevPos, 10, true, out float _))];
            }
            if (Input.DropScrap.IsDown && !Input.DropScrap.WasDown)
            {
                if (startLocation == Vector2.Zero)
                {
                    startLocation = mousePos;
                }
                else
                {
                    if (comp != null)
                    {
                        comp.GetColliders =
                        [
                            .. comp.GetColliders,
                            new LineCollider(startLocation, mousePos, Input.ToggleAimAssist.IsDown),
                        ];
                    }
                    else
                    {
                        comp = new Colliders(delegate () { return [new LineCollider(startLocation, mousePos)]; });
                        Engine.SaveGame.CurrentMission.Add(comp);
                    }
                    startLocation = Vector2.Zero;
                }
            }
            if (Input.Tab.IsDown && !Input.Tab.WasDown)
            {
                if (comp != null)
                {
                    foreach (var collider in comp.GetColliders)
                    {
                        Debug.WriteLine(collider.Print());
                    }
                }
            }
        }
        if (Progression > -1 && IsEnabled)
        {
            if (dockedEntity == null)
            {
                if (Progression > -1 || SaveGame.DebugMode)
                {
                    Items c = Items.Scrap;
                    if (Input.Construct.WasDown)
                    {
                        float dist = (Engine.Cursor.CursorPosition - Engine.BackBuffer / 2).Length();
                        var constructs = new List<(Items item, string description, Texture2D sprite)>()
                        {
                        (Items.CryoBarricade, "Req. 1 scrap, Cools nearby entities and blocks damage, 20 integrity.", Assets.Get(Sprites.CryoBarricade)),
                        (Items.Trap, "Req. 1 scrap, Attacks enemies. 8 integrity.", Assets.Get(Sprites.Trap)),
                        (Items.Bomb, "Req. 1 scrap, 100 dmg to all in radius when destroyed. 3 integrity.", Assets.Get(Sprites.Bomb)),
                        (Items.Furnace, "Req. 1 scrap, Can be docked to, enables module repair and storage.", Assets.Get(Sprites.Furnace)),
                        (Items.FaradayShield, "Req. 1 scrap, Hides modules and protects the player in its radius.", Assets.Get(Sprites.Explosive))
                        };
                        if (Progression > 3)
                        {
                            constructs.Add((Items.MakeshiftMothership, "Req. 3 scrap, deployable garage. Use metal to upgrade.", Assets.Get(Sprites.Mothership)));
                        }
                        if (Mission.missions[Engine.SaveGame.CurrentMissionIndex].data.Name == "???")
                        {
                            constructs.Add((Items.QuantumResonator, "1 scrap to construct. Be ready.", Assets.Get(Sprites.QuantumResonator)));
                        }
                        float angle = 0;
                        Color color;
                        for (float i = 0; i < constructs.Count; i++)
                        {
                            Vector2 dir = Util.ToUnitVector(angle);
                            Vector2 mouseDir = FireDirection;
                            if (dir.X * mouseDir.X + dir.Y * mouseDir.Y > 1f - 0.9f / constructs.Count && dist > 300)
                            {
                                color = Color.White;
                                ParticleManager.Add(new Particle(null, new Vector2(0, -100) + Position, 0, Color.White) { drawText = constructs[(int)i].description });
                                c = constructs[(int)i].item;
                            }
                            else
                            {
                                color = Color.Cyan;
                            }
                            ParticleManager.Add(new Particle(constructs[(int)i].sprite, dir * 45 + Position, 0, color));
                            angle += MathF.Tau / constructs.Count;
                        }
                    }
                    if(c != Items.Scrap && !Input.Construct.IsDown)
                    {
                        int scrapCount = 0;
                        Entity firstScrap = null;
                        foreach (var pickup in leashedMaterials)
                        {
                            if (pickup is not Module)
                            {
                                scrapCount++;
                                firstScrap ??= pickup;
                            }
                        }
                        if(firstScrap != null)
                        {
                            Pickup construct = null;
                            switch (c)
                            {
                                case Items.CryoBarricade:
                                    firstScrap.isExpired = true;
                                    construct = Pickup.NewCryoBarricade(firstScrap.Position, firstScrap.Velocity, 0, 0);
                                    break;
                                case Items.Trap:
                                    firstScrap.isExpired = true;
                                    construct = Pickup.NewTrap(firstScrap.Position, firstScrap.Velocity, 0, 0);
                                    break;
                                case Items.Bomb:
                                    firstScrap.isExpired = true;
                                    construct = Pickup.NewBomb(firstScrap.Position, firstScrap.Velocity, 0, 0);
                                    break;
                                case Items.Furnace:
                                    firstScrap.isExpired = true;
                                    construct = Pickup.NewFurnace(firstScrap.Position, firstScrap.Velocity, 0, 0);
                                    break;
                                case Items.MakeshiftMothership:
                                    if (scrapCount >= 3)
                                    {
                                        foreach (var pickup in leashedMaterials)
                                        {
                                            pickup.isExpired = true;
                                        }
                                        leashedMaterials.Clear();
                                        Engine.SaveGame.CurrentMission.Add(NewMakeshiftMothership(Position, Velocity, 0));
                                    }
                                    break;
                                case Items.QuantumResonator:
                                    firstScrap.isExpired = true;
                                    Engine.SaveGame.CurrentMission.Add(NewQuantumResonator(Position));
                                    break;
                                case Items.FaradayShield:
                                    firstScrap.isExpired = true;
                                    construct = Pickup.NewFaradayShield(firstScrap.Position, firstScrap.Velocity, 0, 0);
                                    break;
                                default:
                                    break;
                            }
                            if (construct != null)
                            {
                                foreach (var module in modules.Values)
                                {
                                    module.OnContruct(construct);
                                }
                                Engine.SaveGame.CurrentMission.Add(construct);
                                leashedMaterials.Add(construct);
                            }
                        }
                    }
                }
                if (Input.RMB.IsDown)
                {
                    Vector2 targetDir = FireDirection;
                    if (aimAssist)
                    {
                        Entity nearestEnemy = Util.Nearest(Position, Engine.SaveGame.CurrentMission.GetEntities<Health>());
                        if (nearestEnemy != null && nearestEnemy.Health <= 0)
                        {
                            var relativePos = Vector2.Normalize(nearestEnemy.Position - Position);
                            if (Vector2.Dot(relativePos, FireDirection) > 0.9f)
                            {
                                targetDir = relativePos;
                            }
                        }
                    }
                    List<Entity> miningEnemies = Engine.SaveGame.CurrentMission.Hitscan(Position, targetDir, 120, false, out Vector2 _end);
                    foreach (var entity in miningEnemies)
                    {
                        entity.Mine();
                    }
                    for (float i = 0; i < (_end - Position - FireDirection * 8).Length() / 2; i++)
                    {
                        float lerp = i / 60;
                        Vector3 color = new Vector3(1, 1, 0) * (1 - lerp) + new Vector3(1, 0, 0) * lerp;
                        ParticleManager.Add(new Particle(Assets.Get(Sprites.Dot), targetDir * (i + 4f) * 2 + Position + new Vector2(targetDir.Y, -targetDir.X) * MathF.Sin(i / 2 - Engine.Time * 5) / 2, Util.ToAngle(targetDir), new Color(color.X, color.Y, color.Z) * (1 - lerp)));
                    }
                    if (!Input.RMB.WasDown)
                    {
                        canGatherResources = true;
                        SoundManager.PlayGlobalSound(Assets.Get(Sound.OpenMenu));
                    }
                }
                if (!Input.RMB.IsDown && Input.RMB.WasDown)
                {
                    SoundManager.PlayGlobalSound(Assets.Get(Sound.CloseMenu));
                    canGatherResources = false;
                }
                if (Input.DropScrap.IsDown && !Input.DropScrap.WasDown)
                {
                    leashedMaterials = [];
                }
                if ((Progression > -1 || SaveGame.DebugMode) && Input.Ability.IsDown && !Input.Ability.WasDown)
                {
                    foreach (var module in modules)
                    {
                        module.Value.OnAbility();
                    }
                }
                EngineDirection = Input.Engine.Direction;
                isEngineActive = EngineDirection.X != 0 || EngineDirection.Y != 0;
                if (isEngineActive)
                {
                    foreach (var module in modules)
                    {
                        module.Value.OnEngine();
                    }
                }
                if (modules[ModuleType.Engines].Type != Modules.EmergencyEngine) //Custom control scheme for the terrible engine
                {
                    if (Math.Abs(Angle - Util.ToAngle(FireDirection)) > MathF.PI)
                    {
                        Angle += MathF.Tau * -MathF.Sign(Angle);

                    }
                    float lerp = Util.FIED(0.001f);
                    Angle = Angle * (lerp) + Util.ToAngle(FireDirection) * (1 - lerp);
                }
                if (Input.LMB.IsDown && swapCd <= 0)
                {
                    foreach (var module in modules)
                    {
                        module.Value.OnShoot();
                    }
                }
            }
            if (Input.Dock.IsDown && !Input.Dock.WasDown)
            {
                Dock();
            }
            smokeParticles.position = Position;
            smokeParticles.offsetVelocity = Velocity;
            if (Util.Random.Next(0, 2) == 0)
            {
                smokeParticles.Update();
            }
        }
        if (isEngineActive)
        {
            SoundManager.PlayLoopedSound(engineSounds);
        }
    }
    public Vector2 IdealSpeedWithVelocity(float _speed)
    {
        //Derivation
        //Assume target vector is normalized and is ideal bullet velocity
        //Thus, velocity should be any point on the line (x, y) = t * (targetVector.X, targetVector.Y)
        //Using the circle formula, speed^2 = (x pos of point on line - current x velocity)^2 + (y pos on line - y velocity)^2
        //Substitute and rearrange: t^2(targetVector.X^2 + targetVector.Y^2) - 2t(targetVector.X * velocity.X + targetVector.Y * velocity.Y) + (velocity.Y^2 + velocity.X^2 - speed^2)
        //Then, use quadratic formula and solve for t, then multiply by targetVector to get the best possible velocity for the bullet
        if (aimAssist)
        {
            Vector2 vel = Velocity;
            float b = FireDirection.X * vel.X + FireDirection.Y * vel.Y;
            float c = vel.X * vel.X + vel.Y * vel.Y - _speed * _speed;
            float disc = Math.Max(b * b - c, 0);
            return FireDirection * Math.Max((b + MathF.Sqrt(disc)), 0);
        }
        return FireDirection * _speed + Velocity;
    }
    public bool Dock(bool _withVelocity = true, bool _silent = false)
    {
        Dockable dockableEntity = Engine.SaveGame.CurrentMission.NearestDockableEntity(this);
        if (dockableEntity == null || Vector2.DistanceSquared(Position, dockableEntity.Entity.Position) > 1250)
        {
            return false;
        }

        if (dockedEntity != null)
        {
            if (dockedEntity.Menu != null)
            {
                dockedEntity.Menu.IsEnabled = false;
            }
            dockedEntity = null;
            isEngineActive = false;
            if (_withVelocity)
            {
                Velocity += new Vector2(0, -2);
            }
            if(!_silent)
            {
                SoundManager.PlayGlobalSound(Assets.Get(Sound.Undock));
            }
            if (Engine.VirtualUI.selectedIcon is Pickup pickup)
            {
                Engine.VirtualUI.selectedIcon = null;
                Events.UpdateInventoryUI();
                pickup.isExpired = false;
                pickup.Position = dockableEntity.Entity.Position;
                leashedMaterials.Add(pickup);
                Engine.SaveGame.CurrentMission.Add(pickup);
            }
        }
        else
        {
            dockedEntity = dockableEntity;
            if (dockedEntity.Menu != null)
            {
                dockedEntity.Menu.IsEnabled = true;
            }
            if (leashedMaterials.Contains(dockableEntity.Entity))
            {
                leashedMaterials.Remove(dockableEntity.Entity as Pickup);
            }
            isEngineActive = false;
            if(!_silent)
            {
                SoundManager.PlayGlobalSound(Assets.Get(Sound.Dock));
            }
            if (dockedEntity.HasInventory)
            {
                for (int i = 0; i < leashedMaterials.Count; i++)
                {
                    //Launches the leashed material away if the docking module cannot store it
                    leashedMaterials[i].Velocity += Util.GetAcceleration(leashedMaterials[i].Position) * 15;
                    bool isFull = true;
                    for (int j = 0; j < Engine.SaveGame.Inventory.Length; j++)
                    {
                        if (Engine.SaveGame.Inventory[j] == null)
                        {
                            isFull = false;
                            break;
                        }
                    }
                    if (isFull)
                    {
                        continue;
                    }
                    Dockable.AddItem(leashedMaterials[i]);
                    leashedMaterials[i].isExpired = true;
                }
                leashedMaterials.Clear();
            }
        }
        Engine.ShakeScreen(0.35f);
        return true;
    }
    public int PlayerCollide(int _damage, bool _ignoreImmunity = false)
    {
        if(IsCapsule)
        {
            leashedMaterials.Clear();
            SoundManager.PlaySound(Assets.Get(Sound.ShieldHit), Position);
            if(deathCd > 1) //Threshold makes sure the escape code runs correctly.
            {
                if(deathCd > _damage + 1)
                {
                    deathCd -= _damage;
                }
                else
                {
                    deathCd = 1;
                }
            }
            return 0;
        }
        if (dockedEntity != null)
        {
            //Note: applied statuses will NOT apply to the docked entity
            dockedEntity.Collide(_damage);
            return 0;
        }
        if (!_ignoreImmunity)
        {
            foreach (var module in modules)
            {
                _damage = module.Value.OnCollide(_damage);
            }
        }
        _damage = Statuses.ModifyDamage(_damage);
        if(restartCd > 0)
        {
            _damage = (int)(_damage*0.5f);
        }
        if (_damage > 0 && (invincibilityCd <= 0 || _ignoreImmunity))
        {
            Engine.Self.StoppedFrames = _damage / 10 + 2;
            ApplyWork(_damage);
            Flash(Color.White);
            Engine.ShakeScreen(0.08f * _damage);
            //Helps to cushion huge hits
            //Player will never be one shot when at high health
            cachedDamage += Math.Min(50, _damage);
            SoundManager.PlaySound(Assets.Get(Sound.Hit), Position);
            if (!_ignoreImmunity)
            {
                invincibilityCd = 1;
            }
            ParticleManager.Add(new Particle(null, 1, Position + new Vector2(0, -1), new Vector2(0, -1.5f), 0, 0, Color.Red, Color.Transparent) { drawText = $"{_damage}" });
            //Part and Fuse Failure
            if (Progression > 0 && restartCd <= 0)
            {
                //If a module is failed, further collisions damage fuses
                var targetFuse = Util.Random.Next(0, powerFuses.Length);
                var failedPart = (ModuleType)Util.Random.Next(0, 4);
                float threshold = 1 - 1 / _damage;
                if (Util.Random.NextSingle() < threshold && modules[(ModuleType)targetFuse].isFailed && powerFuses[targetFuse])
                {
                    powerFuses[targetFuse] = false;
                    ParticleManager.Add(new Particle(null, 2, Position + new Vector2(0, -3), new Vector2(0, -0.75f), 0, 0, Color.Red, Color.Transparent) { drawText = "Fuse damaged!" });
                    SoundManager.PlaySound(Assets.Get(Sound.Beep), Position);
                    Events.UpdateFuseUI(modulePower, powerFuses, spareFuses, this);
                }
                else if (Util.Random.Next(0, 12) == 0)
                {
                    if (modules[failedPart].isFailed)
                    {
                        failedPart = ModuleType.Core;
                        if (Core.isFailed)
                        {
                            return _damage;
                        }
                    }
                    modules[failedPart].isFailed = true;
                    RandomEffect.ApplyRandomEffect(this);
                    ParticleManager.Add(new Particle(null, 2, Position + new Vector2(0, -3), new Vector2(0, -0.75f), 0, 0, Color.Red, Color.Transparent) { drawText = $"{failedPart} has failed!" });
                    SoundManager.PlaySound(Assets.Get(Sound.Beep), Position);
                    Events.UpdateModulesStatus(IsEnabled, modules.Select((m) => m.Value.isFailed));
                }
            }
            return _damage;
        }
        else if (_damage < 0)
        {
            int healed = 0;
            while (_damage < 0)
            {
                Module module = modules[(ModuleType)Util.Random.Next(0, 5)];
                if (module.Health < module.MaxHealth)
                {
                    module.Health++;
                    healed++;
                }
                _damage += 1;
            }
            SoundManager.PlaySound(Assets.Get(Sound.Full), Position);
            ParticleManager.Add(new Particle(null, 1, Position + new Vector2(0, -1), new Vector2(0, -1.5f), 0, 0, Color.Green, Color.Transparent) { drawText = $"{healed}" });
        }
        return 0;
    }
    public void ToggleFuse(int i)
    {
        bool fuse = powerFuses[i];
        if ((UI.Fuses[i].Item == null) != fuse)
        {
            return;
        }
        powerFuses[i] = !fuse;
        Events.UpdateFuseUI(modulePower, powerFuses, spareFuses, this);
    }
    public void AddFuse()
    {
        spareFuses++;
        Events.UpdateFuseUI(modulePower, powerFuses, spareFuses, this);
    }
    public void UpdateSpares()
    {
        spareFuses = UI.FuseCounter.Count;
    }
    public void SetPower(int i, float value)
    {
        modulePower[i] = (int)Math.Round(value);
        float sum = 0;
        foreach(var val in modulePower)
        {
            sum += val;
        }
        float max = 0;
        foreach(var val in powerFuses)
        {
            if (val)
            {
                max += 2;
            }
        }
        if(max < sum)
        {
            UI.FuseDial.Target = 0;
        }
        else
        {
            UI.FuseDial.Target = sum / max;
        }
        Events.UpdateFuseUI(modulePower, powerFuses, spareFuses, this);
    }
    private int CountFuses(ModuleType _module)
    {
        int count = Statuses.PowerBonus + modulePower[(int)_module];
        if (modules[_module].isFailed)
        {
            count--;
        }
        return count;
    }
    public override void Draw(SpriteBatch _spriteBatch)
    {
        if (Progression <= -1)
        {
            return;
        }
        if (dockedEntity != null)
        {
            if(dockedEntity.Menu == null || !dockedEntity.Menu.IsEnabled)
            {
                return;
            }
            var menuPosition = Engine.Camera.Position + (dockedEntity.Menu.UnitPosition * Engine.BackBuffer / 2) / Engine.Camera.Zoom;
            var dir = Vector2.Normalize(Engine.Camera.Position + dockedEntity.Menu.UnitPosition * Engine.BackBuffer / 2 / Engine.Camera.Zoom - dockedEntity.Entity.Position);
            Vector2 p1 = dockedEntity.Entity.Position + new Vector2(dir.Y, -dir.X) * dockedEntity.Entity.ColliderRadius * 0.5f + dir * dockedEntity.Entity.ColliderRadius * 1.25f;
            Vector2 p3 = dockedEntity.Entity.Position + new Vector2(-dir.Y, dir.X) * dockedEntity.Entity.ColliderRadius * 0.5f + dir * dockedEntity.Entity.ColliderRadius * 1.25f;
            Vector2 o1 = Vector2.Zero;
            Vector2 o2 = Vector2.Zero;
            Vector2 sz = dockedEntity.Menu.Size / Engine.Camera.Zoom - Vector2.One * UIManager.UIScale;
            if ((p1.Y > menuPosition.Y + sz.Y && p1.X > menuPosition.X - sz.X) || p1.X > menuPosition.X + sz.X)
            {
                o1.Y = 1;
            }
            if ((p1.X > menuPosition.X + sz.X && p1.Y < menuPosition.Y + sz.Y) || p1.Y < menuPosition.Y - sz.Y)
            {
                o1.X = 1;
            }
            if ((p3.Y > menuPosition.Y + sz.Y && p3.X < menuPosition.X + sz.X) || p3.X < menuPosition.X - sz.X)
            {
                o2.Y = 1;
            }
            if ((p3.X > menuPosition.X + sz.X && p3.Y > menuPosition.Y - sz.Y) || p3.Y > menuPosition.Y + sz.Y)
            {
                o2.X = 1;
            }

            Vector2 p2 = menuPosition + o1 * sz * 2 - sz;
            Vector2 p4 = menuPosition + o2 * sz * 2 - sz;

            float a1 = Util.ToAngle(p2 - p1);
            float a2 = Util.ToAngle(p4 - p3);

            if(!(dockedEntity.Entity.Position.X + dockedEntity.Entity.ColliderRadius * 1.35f > menuPosition.X - sz.X && dockedEntity.Entity.Position.X - dockedEntity.Entity.ColliderRadius * 1.35f < menuPosition.X + sz.X 
                && dockedEntity.Entity.Position.Y + dockedEntity.Entity.ColliderRadius * 1.35f > menuPosition.Y - sz.Y && dockedEntity.Entity.Position.Y - dockedEntity.Entity.ColliderRadius * 1.35f < menuPosition.Y + sz.Y))
            {
                _spriteBatch.Draw(Engine.Line, (p1+p2)/2, null, Color.Cyan * 0.25f, a1, Vector2.One/2, new Vector2((int)MathF.Round(UIManager.UIScale), (int)MathF.Round((p2 - p1).Length())), 0, 0);
                _spriteBatch.Draw(Engine.Line, (p3+p4)/2, null, Color.Cyan * 0.25f, a2, Vector2.One/2, new Vector2((int)MathF.Round(UIManager.UIScale), (int)MathF.Round((p4 - p3).Length())), 0, 0);
            }
            return;
        }
        float angle;
        if(swapCd > 0)
        {
            for(float i = 0; i < (0.5f - swapCd) * 200; i++)
            {
                angle = i / 100 * MathF.Tau;
                _spriteBatch.Draw(Assets.Get(Sprites.Dot), Util.ToUnitVector(angle) * 30 + Position, null, Color.Green, angle, Assets.DimsOf(Sprites.Dot), 1, 0, 0);
            }
        }
        if (Util.GetAtmospherePressure(this) > 1f && !IsCapsule)
        {
            ParticleManager.Add(new Particle(null, Position + new Vector2(0, 50), 0, Color.Red) { drawText = "Danger: Pressure Alert!" });
        }
        Statuses.Draw(_spriteBatch, this);
        for (int i = 0; i < leashedMaterials.Count; i++)
        {
            var prev = i == 0 ? this as Entity : leashedMaterials[i - 1];
            float d = Vector2.Distance(prev.Position, leashedMaterials[i].Position);
            Vector2 relativePosition = leashedMaterials[i].Position - prev.Position;
            Vector2 relativeVelocity = leashedMaterials[i].Velocity - prev.Velocity;
            for (float f = prev.ColliderRadius / 2; f < d - leashedMaterials[i].ColliderRadius / 2; f += 6)
            {
                float lerp = f / d;
                ParticleManager.Add(new Particle(Assets.Get(Sprites.Dot), prev.Position + relativePosition * lerp + MathF.Sqrt(d) * relativeVelocity * (1 - (2 * lerp - 1) * (2 * lerp - 1)), 0, Color.Cyan * 0.5f));
            }
        }
        if (Position.Length() > Mission.missions[Engine.SaveGame.CurrentMissionIndex].data.EdgeRadius)
        {
            _spriteBatch.Draw(Assets.Get(Sprites.Arrow), Position - Vector2.Normalize(Position) * 25, null, Color, Util.ToAngle(-Position), Assets.DimsOf(Sprites.Arrow) / 2, 1, 0, 0.2f);
            _spriteBatch.DrawString(Assets.Rasterforge, "Return to planet.", Engine.Camera.Position - new Vector2(Assets.Rasterforge.MeasureString("Return to planet.").X / 2, 225), Color.Crimson);
        }
        base.Draw(_spriteBatch);

        if (!IsCapsule)
        {
            return;
        }
        float time = (60 - deathCd) / 10;
        float max = 6;
        float count = Math.Clamp(time, 0, max);
        angle = 0;
        for (float i = 0; i < count * 50; i++)
        {
            float ratio = 1 - i / (50 * max);
            Vector3 col = (new Vector3(127, 255, 255) * (1 - ratio) + new Vector3(127, 0, 255) * ratio);
            angle += MathF.PI / 3;
            ParticleManager.Add(new Particle(Assets.Get(Sprites.Dot), Util.ToUnitVector(angle + time) * 100 * (ratio + 0.1f) + Position + Velocity, angle + time, new Color(col.X / 255, col.Y / 255, col.Z / 255)));
        }
        ParticleManager.Add(new Particle(null, Position + new Vector2(0, 25), 0, Color.Orange) { drawText = $"Warp out: {MathF.Round((deathCd) * 10) / 10} seconds" });
    }
    public string Serialize()
    {
        var fuses = new StringBuilder();
        foreach (var fuse in modulePower)
        {
            fuses.Append($"{fuse},");
        }
        fuses.Remove(fuses.Length - 1, 1);
        var modules = new StringBuilder();
        foreach (var module in this.modules)
        {
            modules.Append($"{module.Value.Serialize()},");
        }
        if (SecondaryWeapon != null)
        {
            modules.Append($"{SecondaryWeapon.Serialize()}");
        }
        else
        {
            modules.Append("null");
        }
        return $"{{{spareFuses},{aimAssist},{{{fuses}}},{modules}}}";
    }
}
public static class RandomEffect
{
    private static List<Action<Player>> effects = [
        delegate(Player _player) { _player.Explode(20, 100); }, //Explosion
        delegate(Player _player) { _player.Statuses.ApplyStatus(new Fire(3, Color.Wheat)); }, //Burn
        delegate(Player _player) { foreach(var module in _player.modules) { module.Value.OnAbility(); } }, //Misfire
        delegate(Player _player) { _player.GetComponent<Stealth>().RevealDuration = 2; }, //Reveal
        delegate(Player _player) { _player.Disable(); }, //Disable
        delegate(Player _player) { _player.Statuses.ApplyStatus(new Healing(2)); }, //Heal
    ];
    public static void ApplyRandomEffect(Player _player)
    {
        effects[Util.Random.Next(0, effects.Count)](_player);
    }
}