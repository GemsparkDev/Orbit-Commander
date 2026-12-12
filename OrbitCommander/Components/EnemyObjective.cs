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
public class EnemyObjective : IComponent
{
    List<Objective> objectives = [];
    public Objective TryRetrieveAndInitialize(Entity _entity, IEnumerable<ObjectiveTags> _whitelist)
    {
        Objective returnObjective = objectives.Where(x => !x.IsFilled && x.Tags.Intersect(_whitelist).Any()).FirstOrDefault();
        returnObjective?.Assign(_entity);
        return returnObjective;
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
    public abstract bool IsFilled { get; }
    public abstract bool Assign(Entity _entity);
}
public class SquadObjective(Vector2 _position) : Objective([ObjectiveTags.Enemy])
{
    public override bool IsFilled => Leader != null;
    public Vector2 Position { get; set; } = _position;
    public Entity Leader { get; set; }
    public override bool Assign(Entity _entity)
    {
        if(!_entity.HasComponent<Health>())
        {
            return false;
        }
        Leader = _entity;
        return true;
    }
    public override void IdleActivity(Entity _entity)
    {
        _entity.GoToPosition(Position, 5);
    }
}
public class SquadSupportObjective(SquadObjective _leader, float _angle, float _distance) : Objective([ObjectiveTags.Enemy])
{
    public override bool IsFilled => Follower != null;
    public float Angle { get; set; } = _angle;
    public float Distance { get; set; } = _distance;
    public Entity Follower { get; set; }
    public override bool Assign(Entity _entity)
    {
        var health = _entity.GetComponent<Health>();
        if(health == null)
        {
            return false;
        }
        if(_leader.Leader == null)
        {
            _leader.Assign(_entity);
        }
        else if(_leader.Leader.GetComponent<Health>().MaxHealth < health.MaxHealth)
        {
            var leader = _leader.Leader;
            _leader.Assign(_entity);
            Follower = leader;
        }
        else
        {
            Follower = _entity;
        }
        return true;
    }
    public override void IdleActivity(Entity _entity)
    {
        _entity.GoToPosition(_leader.Leader.Position + Util.ToUnitVector(_leader.Leader.Angle + Angle) * Distance, 5);
    }
}
public class AssembleObjective(Planet _planet, Vector2 _offset, Vector2 _velocityOffset, CreateEntity _createEntity) : Objective([ObjectiveTags.Support])
{
    public override bool IsFilled => throw new NotImplementedException();
    public Entity Assembler { get; set; }
    float cd = 10;

    public override bool Assign(Entity _entity)
    {
        Assembler = _entity;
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
public enum ObjectiveTags
{
    Enemy,
    Support,
}
