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
}
public abstract class Objective
{
    public int Priority { get; set; } = 1;
    public abstract void IdleActivity(Entity _entity);
}
public class SquadObjective(Vector2 _position) : Objective
{
    public override void IdleActivity(Entity _entity)
    {
        _entity.GoToPosition(_position, 5);
    }
}
