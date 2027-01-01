// SPDX-FileCopyrightText: 2026 - 2027 University of Manchester
//
// SPDX-License-Identifier: apache-2.0

// JavaScript for SkillsGraph component
window.skillsGraph = {
    instance: null,
    dotNetReference: null,
    originalPositions: new Map(),
    focusedNode: null,
    originalViewport: null,
    restoreTimer: null,
    focusTimer: null,
    animationToken: 0,

    // Layout configuration
    config: {
        peoplePerRing: 20,
        personRingSpacing: 105,
        skillSpacingX: 125,
        skillSpacingY: 75,
        focusSpacingX: 130,
        focusSpacingY: 90,
        focusDuration: 450,
        restoreDelay: 500,
        padding: 50
    },

    // Register the Blazor component for callbacks
    setDotNetReference: function (reference) {
        this.dotNetReference = reference;
    },

    // Notify Blazor when the selected graph node changes
    notifySelectionChanged: function () {
        if (!this.dotNetReference) return;

        this.dotNetReference.invokeMethodAsync('OnGraphSelectionChanged', this.focusedNode)
            .catch(error => console.error('Skills graph selection callback failed:', error));
    },

    // Select a node programmatically or through a graph click
    selectNode: function (nodeId) {
        const cy = this.instance;
        if (!cy) return;

        // Clear selection if no node ID was provided
        if (!nodeId) {
            if (this.focusedNode) this.restoreGraph();
            return;
        }

        const node = cy.getElementById(nodeId);
        if (node.empty()) return;

        // Clicking the selected node again restores the graph
        if (this.focusedNode === node.id()) {
            this.restoreGraph();
            return;
        }

        // Reset the previous selection before switching
        if (this.focusedNode) {
            clearTimeout(this.focusTimer);
            clearTimeout(this.restoreTimer);
            ++this.animationToken;

            cy.nodes().stop(true);
            cy.stop(true);
            cy.nodes().positions(n => this.originalPositions.get(n.id()));

            cy.batch(() => {
                cy.elements().removeClass('dimmed highlighted');
            });

            this.focusedNode = null;
        }

        this.focusNode(node);
    },

    // Assign skills alphabetically, starting nearest the centre
    calculateSkillPositions: function (skills) {
        const positions = new Map();
        const count = skills.length;
        if (!count) return { positions, radius: 0 };

        const { skillSpacingX: dx, skillSpacingY: dy } = this.config;

        // Generate staggered grid positions and select the closest to the centre
        const extent = Math.ceil(Math.sqrt(count)) + 2;
        const candidates = [];

        for (let row = -extent; row <= extent; row++) {
            for (let col = -extent; col <= extent; col++) {
                const x = (col + (Math.abs(row) % 2) * 0.5) * dx;
                const y = row * dy;
                candidates.push({ x, y, distance: x * x + y * y });
            }
        }

        candidates.sort((a, b) => a.distance - b.distance);

        // Most commonly held skills go nearest the centre
        skills.forEach((skill, index) => {
            positions.set(skill.id(), { x: candidates[index].x, y: candidates[index].y });
        });

        // Account for the actual node dimensions when calculating the boundary
        const radius = Math.max(...candidates.slice(0, count)
            .map(p => Math.hypot(p.x, p.y))) + 80;

        return { positions, radius };
    },

    // Arrange people alphabetically clockwise, starting with the outermost ring
    calculatePersonPositions: function (people, innerRadius) {
        const positions = new Map();
        const { peoplePerRing, personRingSpacing } = this.config;
        const rings = Math.ceil(people.length / peoplePerRing);
        const startRadius = innerRadius + 75;

        for (let ring = 0; ring < rings; ring++) {
            const start = ring * peoplePerRing;
            const group = people.slice(start, start + peoplePerRing);
            const radius = startRadius + (rings - ring - 1) * personRingSpacing;

            group.forEach((person, index) => {
                const angle = -Math.PI / 2 +
                    (2 * Math.PI * (index + (ring % 2) * 0.5)) / group.length;

                positions.set(person.id(), {
                    x: radius * Math.cos(angle),
                    y: radius * Math.sin(angle)
                });
            });
        }

        return positions;
    },

    // Calculate the resting positions of the entire graph
    calculateLayout: function (cy) {
        const people = cy.nodes('[type="person"]').toArray();
        const skills = cy.nodes('[type="skill"]').toArray();

        // Arrange skills alphabetically, starting at the centre
        skills.sort((a, b) => a.data('label').localeCompare(b.data('label')));

        // Sort people alphabetically for consistent positioning
        people.sort((a, b) => a.data('label').localeCompare(b.data('label')));

        const skillLayout = this.calculateSkillPositions(skills);
        const personPositions = this.calculatePersonPositions(people, skillLayout.radius);

        this.originalPositions = new Map([
            ...skillLayout.positions,
            ...personPositions
        ]);

        return this.originalPositions;
    },

    // Calculate compact positions for a focused neighbourhood
    calculateFocusPositions: function (node, neighbours) {
        const positions = new Map();
        const { focusSpacingX: dx, focusSpacingY: dy } = this.config;
        const centre = node.position();

        // Use a staggered grid around the selected node
        const count = neighbours.length;
        const extent = Math.ceil(Math.sqrt(count)) + 2;
        const candidates = [];

        for (let row = -extent; row <= extent; row++) {
            for (let col = -extent; col <= extent; col++) {
                const x = (col + (Math.abs(row) % 2) * 0.5) * dx;
                const y = row * dy;

                // Leave the centre free for the selected node
                if (Math.abs(x) < dx && Math.abs(y) < dy) continue;

                candidates.push({ x, y, distance: x * x + y * y });
            }
        }

        candidates.sort((a, b) => a.distance - b.distance);

        neighbours.forEach((neighbour, index) => {
            positions.set(neighbour.id(), {
                x: centre.x + candidates[index].x,
                y: centre.y + candidates[index].y
            });
        });

        return positions;
    },

    // Highlight and animate the selected node's neighbourhood
    focusNode: function (node) {
        const cy = this.instance;
        if (!cy) return;

        clearTimeout(this.restoreTimer);
        clearTimeout(this.focusTimer);
        const token = ++this.animationToken;

        this.focusedNode = node.id();
        if (!this.originalViewport) {
            this.originalViewport = {
                zoom: cy.zoom(),
                pan: { ...cy.pan() }
            };
        }

        const connected = node.closedNeighborhood();
        const neighbours = node.neighborhood().nodes().toArray();
        const positions = this.calculateFocusPositions(node, neighbours);

        // Fade unrelated elements
        cy.batch(() => {
            cy.elements().addClass('dimmed');
            connected.removeClass('dimmed').addClass('highlighted');
        });

        // Stop any existing animations
        cy.nodes().stop();
        cy.stop();

        // Bring connected nodes towards the selected node
        neighbours.forEach(neighbour => {
            neighbour.animate({
                position: positions.get(neighbour.id())
            }, {
                duration: this.config.focusDuration,
                easing: 'ease-out-cubic'
            });
        });

        // Once nodes have moved, zoom to show the compact neighbourhood
        this.focusTimer = setTimeout(() => {
            if (token !== this.animationToken || !this.instance || this.focusedNode !== node.id()) return;

            const viewport = cy.getElementById(node.id()).closedNeighborhood();

            cy.animate({
                fit: {
                    eles: viewport,
                    padding: 20
                }
            }, {
                duration: 400,
                easing: 'ease-out-cubic'
            });
        }, this.config.focusDuration + 30);
    },

    // Schedule restoration after the pointer leaves the focused area
    scheduleRestore: function () {
        clearTimeout(this.restoreTimer);

        this.restoreTimer = setTimeout(() => {
            this.restoreGraph();
        }, this.config.restoreDelay);
    },

    // Restore the original graph layout and viewport
    restoreGraph: function () {
        const cy = this.instance;
        if (!cy || !this.focusedNode) return;

        clearTimeout(this.restoreTimer);
        clearTimeout(this.focusTimer);
        ++this.animationToken;

        const viewport = this.originalViewport;
        this.focusedNode = null;
        this.originalViewport = null;

        // Stop existing animations
        cy.nodes().stop();
        cy.stop();

        // Restore all nodes to their original positions
        cy.nodes().forEach(node => {
            const position = this.originalPositions.get(node.id());

            if (position) {
                node.animate({
                    position: position
                }, {
                    duration: this.config.focusDuration,
                    easing: 'ease-out-cubic'
                });
            }
        });

        // Restore the user's previous viewport
        if (viewport) {
            cy.animate({
                zoom: viewport.zoom,
                pan: viewport.pan
            }, {
                duration: this.config.focusDuration,
                easing: 'ease-out-cubic'
            });
        }

        // Restore normal styling
        cy.batch(() => {
            cy.elements().removeClass('dimmed highlighted');
        });
    },

    render: function (containerId, nodes, edges) {
        this.destroy();

        // Read colours from the current Radzen theme
        const theme = getComputedStyle(document.documentElement);
        const primaryColour = theme.getPropertyValue('--rz-primary').trim();
        const secondaryColour = theme.getPropertyValue('--rz-secondary').trim();
        const onPrimaryColour = theme.getPropertyValue('--rz-on-primary').trim();
        const onSecondaryColour = theme.getPropertyValue('--rz-on-secondary').trim();
        const edgeColour = theme.getPropertyValue('--rz-text-body1-color').trim();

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
                        'background-color': primaryColour,
                        'label': 'data(label)',
                        'color': onPrimaryColour,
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
                        'background-color': secondaryColour,
                        'label': 'data(label)',
                        'color': onSecondaryColour,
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
                        'width': 1.5,
                        'line-color': edgeColour,
                        'opacity': 0.35,
                        'curve-style': 'straight'
                    }
                },
                {
                    selector: '.dimmed',
                    style: {
                        'opacity': 0.05,
                        'text-opacity': 0.05
                    }
                },
                {
                    selector: '.highlighted',
                    style: {
                        'opacity': 1,
                        'text-opacity': 1,
                        'border-width': 3,
                        'border-color': theme.getPropertyValue('--rz-warning').trim(),
                        'z-index': 999
                    }
                },
                {
                    selector: 'edge.highlighted',
                    style: {
                        'width': 2.5,
                        'opacity': 0.9,
                        'line-color': edgeColour
                    }
                }
            ],
            layout: { name: 'preset', fit: false },
            wheelSensitivity: 1.0,
            autoungrabify: true
        });

        const cy = this.instance;

        // Calculate and apply the custom resting layout
        const positions = this.calculateLayout(cy);

        cy.nodes().positions(node => positions.get(node.id()));
        cy.fit(cy.elements(), this.config.padding);

        // Select or deselect a node and synchronise with Blazor
        cy.on('tap', 'node', event => {
            this.selectNode(event.target.id());
            this.notifySelectionChanged();
        });

        // Deselect when clicking the background
        cy.on('tap', event => {
            if (event.target === cy && this.focusedNode) {
                this.restoreGraph();
                this.notifySelectionChanged();
            }
        });
    },

    destroy: function () {
        clearTimeout(this.restoreTimer);
        clearTimeout(this.focusTimer);
        ++this.animationToken;

        if (this.instance) {
            this.instance.destroy();
            this.instance = null;
        }

        this.originalPositions.clear();
        this.focusedNode = null;
        this.originalViewport = null;
        this.dotNetReference = null;
    }
};