using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Xna.Framework;
using OrbitCommander.Entities;
using OrbitCommander.Core;

namespace OrbitCommander.Components;
internal class EnemyObjective : IComponent
{
    List<Objective> objectives = [];
    public Objective InitializeObjective(Entity _entity, IEnumerable<ObjectiveTags> _whitelist)
    {
        Objective returnObjective = objectives.Where(x => !x.IsFilled && x.Tags.Intersect(_whitelist).Any()).FirstOrDefault();
        returnObjective?.Assign(_entity);
        return returnObjective;
    }
    public bool AllObjectivesFilled => objectives.All(x => x.IsFilled);
}
public abstract class Objective(IEnumerable<ObjectiveTags> _tags)
{
    public IEnumerable<ObjectiveTags> Tags => _tags;
    public int Priority { get; set; } = 1;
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
public enum ObjectiveTags
{
    Enemy,
    Support,
}
