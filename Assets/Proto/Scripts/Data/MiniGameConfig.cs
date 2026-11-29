using System;
using System.Collections.Generic;
using UnityEngine;

namespace Proto
{
    [Serializable]
    public class ColorDirectionPair
    {
        [SerializeField] private string colorId;
        [SerializeField] private string directionId;

        public string ColorId => colorId;
        public string DirectionId => directionId;

        public ColorDirectionPair(string colorId, string directionId)
        {
            this.colorId = colorId;
            this.directionId = directionId;
        }
    }

    [Serializable]
    public class FlaskTarget
    {
        [SerializeField] private string colorId;
        [SerializeField] private string numberId;

        public string ColorId => colorId;
        public string NumberId => numberId;

        public FlaskTarget(string colorId, string numberId)
        {
            this.colorId = colorId;
            this.numberId = numberId;
        }
    }

    [CreateAssetMenu(fileName = "MiniGameConfig", menuName = "Proto/MiniGame Config")]
    public class MiniGameConfig : ScriptableObject
    {
        [Header("Puzzle 1: 5x5 Sequence (1 -> 6)")]
        [SerializeField] private int[] puzzle1SequenceCellIndices = { 6, 18, 2, 20, 14, 12 };

        [Header("Puzzle 2: 5x5 Color -> Direction")]
        [SerializeField] private List<ColorDirectionPair> puzzle2Pairs = new List<ColorDirectionPair>();

        [Header("Puzzle 3: 3 Concentric Discs")]
        [SerializeField] private string[] puzzle3PerimeterColorIds = { "col_yellow", "col_blue", "col_green", "col_red" };
        [SerializeField] private string[] puzzle3RingTargetColorIds = { "col_blue", "col_yellow", "col_green" };
        [SerializeField] private int[] puzzle3RingStartPositions = { 3, 2, 0 };

        [Header("Puzzle 4: 3 Flasks (1..6)")]
        [SerializeField] private List<FlaskTarget> puzzle4FlaskTargets = new List<FlaskTarget>();

        public IReadOnlyList<int> Puzzle1SequenceCellIndices => puzzle1SequenceCellIndices;
        public IReadOnlyList<ColorDirectionPair> Puzzle2Pairs => puzzle2Pairs;
        public IReadOnlyList<string> Puzzle3PerimeterColorIds => puzzle3PerimeterColorIds;
        public IReadOnlyList<string> Puzzle3RingTargetColorIds => puzzle3RingTargetColorIds;
        public IReadOnlyList<int> Puzzle3RingStartPositions => puzzle3RingStartPositions;
        public IReadOnlyList<FlaskTarget> Puzzle4FlaskTargets => puzzle4FlaskTargets;

        [ContextMenu("Populate Default Entries")]
        public void PopulateDefaultEntries()
        {
            puzzle1SequenceCellIndices = new[] { 6, 18, 2, 20, 14, 12 };

            puzzle2Pairs.Clear();
            puzzle2Pairs.Add(new ColorDirectionPair("col_yellow", "dir_up"));
            puzzle2Pairs.Add(new ColorDirectionPair("col_blue", "dir_right"));
            puzzle2Pairs.Add(new ColorDirectionPair("col_green", "dir_left"));
            puzzle2Pairs.Add(new ColorDirectionPair("col_red", "dir_down"));

            puzzle3PerimeterColorIds = new[] { "col_yellow", "col_blue", "col_green", "col_red" };
            puzzle3RingTargetColorIds = new[] { "col_blue", "col_yellow", "col_green" };
            puzzle3RingStartPositions = new[] { 3, 2, 0 };

            puzzle4FlaskTargets.Clear();
            puzzle4FlaskTargets.Add(new FlaskTarget("col_yellow", "num_2"));
            puzzle4FlaskTargets.Add(new FlaskTarget("col_blue", "num_5"));
            puzzle4FlaskTargets.Add(new FlaskTarget("col_green", "num_3"));
        }
    }
}
