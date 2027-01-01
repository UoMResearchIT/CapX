// SPDX-FileCopyrightText: 2026 - 2027 University of Manchester
//
// SPDX-License-Identifier: apache-2.0

using PPMTool.Data.Entities;
using PPMTool.Data.Enums;
using PPMTool.Data.Interfaces;

namespace PPMTool.Data
{
    /// <summary>
    /// Assignment representing information used to plot some kind of capacity / Gantt chart.
    /// </summary>
    public class Assignment : IWithin
    {
        public ProjectStatus ProjectStatus { get; private set; }

        public SubTask SubTask { get; private set; }

        public DateTime StartDate => SubTask.StartDate;

        public DateTime EndDate => SubTask.EndDate;

        public Assignment(SubTask subTask, ProjectStatus projectStatus)
        {
            SubTask = subTask;
            ProjectStatus = projectStatus;
        }

    }
}
