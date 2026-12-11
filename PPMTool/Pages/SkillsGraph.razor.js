// SPDX-FileCopyrightText: 2026 University of Manchester
//
// SPDX-License-Identifier: apache-2.0

// JavaScript for SkillsGraph component
window.skillsGraph = {
    instance: null,

    render: function (containerId, nodes, edges) {
        if (this.instance) this.instance.destroy();

        this.instance = cytoscape({
            container: document.getElementById(containerId),
            elements: [
                ...nodes.map(n => ({ data: n })),
                ...edges.map(e => ({ data: e }))
            ],
            style: [
                {
                    selector: 'node[type="person"]',
                    style: {
                        'shape': 'ellipse',
                        'background-color': '#343a40',
                        'label': 'data(label)',
                        'color': '#ffffff',
                        'text-valign': 'center',
                        'font-size': 12,
                        'width': 90,
                        'height': 90,
                        'text-wrap': 'wrap',
                        'text-max-width': 80
                    }
                },
                {
                    selector: 'node[type="skill"]',
                    style: {
                        'shape': 'ellipse',
                        'background-color': '#008b8b',
                        'label': 'data(label)',
                        'color': '#ffffff',
                        'text-valign': 'center',
                        'font-size': 11,
                        'width': 110,
                        'height': 55,
                        'text-wrap': 'wrap',
                        'text-max-width': 100
                    }
                },
                {
                    selector: 'edge',
                    style: {
                        'width': 1,
                        'line-color': '#adb5bd',
                        'opacity': 0.5,
                        'curve-style': 'bezier'
                    }
                }
            ],
            layout: {
                name: 'cose',
                animate: true,
                animationDuration: 1000,
                animationEasing: 'ease-out',
                fit: true,
                padding: 50,

                // Spread nodes apart and reduce overlap
                nodeRepulsion: () => 100000,
                nodeOverlap: 40,
                idealEdgeLength: () => 200,
                edgeElasticity: () => 100,

                // Reduce the tendency to collapse towards the centre
                gravity: 0.15,

                // Allow the layout more time to settle
                numIter: 3000,

                // Start with random positions
                randomize: true
            },
            wheelSensitivity: 0.8
        });
    },

    destroy: function () {
        if (this.instance) {
            this.instance.destroy();
            this.instance = null;
        }
    }
};