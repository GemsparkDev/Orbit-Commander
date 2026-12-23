using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Xna.Framework;
using OrbitCommander.Entities;
using OrbitCommander.Core;
using OrbitCommander.Particles;

namespace OrbitCommander.Components;
public class Objectives : IComponent
{
    List<Objective> objectives = [];
    public Objective TryRetrieveAndInitialize(Entity _entity, IEnumerable<ObjectiveTags> _whitelist)
    {
        Objective returnObjective = objectives.Where(x => !x.IsFilled && x.Tags.Intersect(_whitelist).Any()).FirstOrDefault();
        returnObjective?.Assign(_entity);
        return returnObjective;
    }
    public void AddObjective(Objective _objective)
    {
        objectives.Add(_objective);
    }
    public void RemoveObjective(int index)
    {
        if(index >= objectives.Count)
        {
            return;
        }
        var objective = objectives[index];
        objective.IsExpired = true;
    }
    public void RemoveObjective(Objective _objective)
    {
        if(objectives.Remove(_objective))
        {
            _objective.IsExpired = true;
        }
    }
    public bool HasType<T>() where T : Objective
    {
        return objectives.Any(x => x is T);
    }
    public void Update()
    {
        objectives = [.. objectives.Where(x => !x.IsExpired)];
    }
    public bool AllObjectivesFilled => objectives.All(x => x.IsFilled);
}
public abstract class Objective(IEnumerable<ObjectiveTags> _tags)
{
    public IEnumerable<ObjectiveTags> Tags => _tags;
    public int Priority { get; set; } = 1;
    public bool IsExpired { get; set; } = false;
    public abstract void IdleActivity(Entity _entity);
    public bool IsFilled => Entity != null;
    public abstract bool Assign(Entity _entity);
    public Entity Entity { get; set; }
}
public class SquadObjective(Vector2 _position, Entity _follower = null) : Objective([ObjectiveTags.Enemy])
{
    public Vector2 Position { get; set; } = _position;
    public override bool Assign(Entity _entity)
    {
        if(!_entity.HasComponent<Health>())
        {
            return false;
        }
        Entity = _entity;
        return true;
    }
    public override void IdleActivity(Entity _entity)
    {
        if(_follower != null)
        {
            _entity.GoToPosition(Position + _follower.Position, 5);
        }
        else
        {
            _entity.GoToPosition(Position, 5);
        }
    }
}
public class SquadSupportObjective(SquadObjective _leader, float _angle, float _distance) : Objective([ObjectiveTags.Enemy])
{
    public float Angle { get; set; } = _angle;
    public float Distance { get; set; } = _distance;
    public override bool Assign(Entity _entity)
    {
        var health = _entity.GetComponent<Health>();
        if(health == null)
        {
            return false;
        }
        if(_leader.Entity == null)
        {
            _leader.Assign(_entity);
        }
        else if(_leader.Entity.GetComponent<Health>().MaxHealth < health.MaxHealth)
        {
            var leader = _leader.Entity;
            _leader.Assign(_entity);
            Entity = leader;
        }
        else
        {
            Entity = _entity;
        }
        return true;
    }
    public override void IdleActivity(Entity _entity)
    {
        _entity.GoToPosition(_leader.Entity.Position + Util.ToUnitVector(_leader.Entity.Angle + Angle) * Distance, 5);
    }
}
public class AssembleObjective(Planet _planet, Vector2 _offset, Vector2 _velocityOffset, CreateEntity _createEntity) : Objective([ObjectiveTags.Support])
{
    float cd = 10;
    public override bool Assign(Entity _entity)
    {
        Entity = _entity;
        return true;
    }

    public override void IdleActivity(Entity _entity)
    {
        if(Vector2.Distance(_entity.Position, _planet.Position + _offset) > 100)
        {
            _entity.GoToPosition(_planet.Position + _offset, 5);
        }
        else
        {
            ParticleManager.Add(new Particle(Assets.Get(Sprites.Dot), 0.5f, _planet.Position + _offset, new Vector2(Util.OneToNegOne(), Util.OneToNegOne()), 0, 0, Color.Yellow, Color.Black));
            cd -= Engine.DeltaSeconds;
        }
        if(cd <= 0)
        {
            _createEntity(_planet.Position + _offset, _planet.Velocity + _velocityOffset, 0, _entity.Team);
            IsExpired = true;
        }
    }
}
public class CollectScrap(Entity _parent) : Objective([ObjectiveTags.Support])
{
    private Entity nearestEnemy;
    bool isValid = true;
    public override bool Assign(Entity _entity)
    {
        Entity = _entity;
        return true;
    }

    public override void IdleActivity(Entity _entity)
    {

        if (nearestEnemy == null || nearestEnemy.isExpired || nearestEnemy.Team != Team.Dead)
        {
            if(!isValid)
            {
                IsExpired = true;
            }
            var entities = Engine.SaveGame.CurrentMission.enemies.Where(x => x.Health <= 0).ToArray();
            if (entities.Length > 0)
            {
                nearestEnemy = entities[Util.Random.Next(0, entities.Length)];
                isValid = false;
            }
        }
        else
        {
            Vector2 targetVector = nearestEnemy.Position - _entity.Position + (nearestEnemy.Velocity - _entity.Velocity) * 8;
            _entity.RotateTowards(Util.ToAngle(targetVector));
            if (Vector2.DistanceSquared(_entity.Position, nearestEnemy.Position) > 60 * 60)
            {
                _entity.GoToPosition(nearestEnemy.Position, 5);
            }
            else
            {
                var targetDir = Vector2.Normalize(nearestEnemy.Position - _entity.Position);
                float length = (nearestEnemy.Position - _entity.Position).Length();

                _entity.GoToPosition(_parent.Position, 4);
                nearestEnemy.Position = _entity.Position + targetDir * 50;
                var c1 = new Vector4(0, 0.5f, 1, 1);
                var c2 = new Vector4(0, 1, 1, 1);

                for (float i = 0; i < length; i += 2)
                {
                    float lerp = i / 60;
                    Vector4 color = c1 * (1 - lerp) + c2 * lerp;
                    ParticleManager.Add(new Particle(Assets.Get(Sprites.Dot), targetDir * (i + 4f) + _entity.Position + new Vector2(targetDir.Y, -targetDir.X) * MathF.Sin(i / 2 - Engine.Time * 5) / 2, Util.ToAngle(targetDir), new Color(color.X, color.Y, color.Z) * color.W));
                }
            }
        }
    }
}
public class ProduceScrap() : Objective([ObjectiveTags.Logistic, ObjectiveTags.Support])
{
    private Entity scrap = null;
    public override bool Assign(Entity _entity)
    {
        if(Entity != null)
        {
            if(Vector2.Distance(_entity.Position, scrap.Position) > 100)
            {
                _entity.GoToPosition(scrap.Position, 5);
                return false;
            }
            Entity = _entity;
            return true;
        }
        var comp = _entity.GetComponent<Smelt>();
        if(comp == null || comp.Value < 1)
        {
            return false;
        }
        Entity = _entity;
        scrap = ItemFactory.NewScrap(_entity.Position, Vector2.Zero, 0);
        comp.Value--;
        Engine.SaveGame.CurrentMission.Add(scrap);
        return true;
    }
    public override void IdleActivity(Entity _entity)
    {
        if(scrap == null)
        {
            IsExpired = true;
        }
        scrap.Velocity = (_entity.Position - scrap.Position) / 100;
    }
}
public enum ObjectiveTags
{
    Enemy,
    Support,
    Logistic,
}
